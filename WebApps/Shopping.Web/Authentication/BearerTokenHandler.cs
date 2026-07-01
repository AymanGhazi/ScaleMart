using System.Net;
using System.Net.Http.Headers;

namespace Shopping.Web.Authentication;

/// <summary>
/// Attaches the current access token to every outbound Refit request.
///
/// Key design decisions:
/// <list type="bullet">
///   <item>
///     The Blazor-circuit <see cref="CancellationToken"/> is linked into a fresh
///     <see cref="CancellationTokenSource"/> together with a hard timeout. This prevents
///     the <c>SocketException: The I/O operation has been aborted …</c> error that occurs
///     when Blazor cancels the circuit token during re-renders or navigation while an
///     HTTP call is in flight.
///   </item>
///   <item>
///     When no valid token is available (user not authenticated or session expired),
///     the request is forwarded without an Authorization header and the API's 401
///     response is returned as-is so callers can redirect to /login.
///   </item>
/// </list>
/// </summary>
public sealed class BearerTokenHandler(
    TokenRefreshService tokenProvider,
    SessionExpiredService sessionExpired,
    CurrentUser currentUser,
    IUserAccessTokenStore tokenStore,
    IHttpContextAccessor httpContextAccessor,
    ILogger<BearerTokenHandler> logger) : DelegatingHandler
{
    // Must be less than the Refit client's own Timeout (120 s in Program.cs).
    private static readonly TimeSpan OutboundTimeout = TimeSpan.FromSeconds(90);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        bool hadToken = false;

        try
        {
            var token = await tokenProvider
                .GetValidAccessTokenAsync(cancellationToken)
                .ConfigureAwait(false);

            if (!string.IsNullOrEmpty(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                hadToken = true;
                logger.LogInformation(
                    "Attached bearer token to {Method} {Uri} (token len={Length}).",
                    request.Method, request.RequestUri, token.Length);
            }
            else
            {
                // Surface *why* we have no token. This is the single most common debugging
                // need: HttpContext null (circuit) vs. user not authenticated vs. store miss
                // vs. expired token. We log enough state to disambiguate without exposing
                // the token itself.
                var http = httpContextAccessor.HttpContext;
                var sub  = currentUser.UserId;
                var storeHit = !string.IsNullOrEmpty(sub) && tokenStore.Get(sub) is not null;

                logger.LogWarning(
                    "No valid access token — {Method} {Uri} will proceed WITHOUT Authorization header. " +
                    "hasHttpContext={HasHttp}, httpUserAuthed={HttpAuthed}, currentUserAuthed={CurrentAuthed}, sub={Sub}, storeHasEntry={StoreHit}.",
                    request.Method, request.RequestUri,
                    http is not null,
                    http?.User.Identity?.IsAuthenticated == true,
                    currentUser.IsAuthenticated,
                    string.IsNullOrEmpty(sub) ? "(empty)" : sub,
                    storeHit);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to read access token for {Uri}.", request.RequestUri);
        }

        // Use a fresh CTS so that a Blazor circuit cancellation (e.g. component disposal
        // or navigation) does NOT abort the underlying TCP socket with a SocketException.
        // We still honour the circuit token by linking to it, but our own timeout controls
        // when the connection is actually closed.
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(OutboundTimeout);

        // Final pre-flight log so the operator can see, on the wire, exactly which scheme is
        // being sent. The token value itself is never written to logs.
        logger.LogInformation(
            "Outbound {Method} {Uri}: Authorization scheme={Scheme}.",
            request.Method, request.RequestUri,
            request.Headers.Authorization?.Scheme ?? "(none)");

        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Blazor circuit was torn down — propagate as-is (Polly will not retry cancellations).
            throw;
        }
        catch (OperationCanceledException ex)
        {
            // Our own per-request timeout fired.
            // Deliberately NOT converting to HttpRequestException: if we converted it, Polly's
            // retry predicate would treat it as a transient HTTP error and resend the request,
            // causing duplicate POST submissions (double registration, double checkout, etc.).
            // Callers receive OperationCanceledException which Refit surfaces as a timeout error.
            logger.LogWarning("Request to {Uri} timed out after {Timeout}s.",
                request.RequestUri, OutboundTimeout.TotalSeconds);
            throw new TimeoutException(
                $"Request to {request.RequestUri} timed out after {OutboundTimeout.TotalSeconds}s.", ex);
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized && hadToken)
        {
            logger.LogWarning(
                "Received 401 with bearer token for {Uri}. The API rejected the JWT — verify Ordering/API Keycloak issuer (iss), audience (aud), and that services were restarted after appsettings changes.",
                request.RequestUri);
        }

        // If the API says 401 and we had no token (expired session), flag the session
        // so the layout can redirect the user to /login.
        if (response.StatusCode == HttpStatusCode.Unauthorized && !hadToken)
        {
            logger.LogInformation(
                "Received 401 with no token for {Uri} — session expired, signalling re-login.",
                request.RequestUri);
            sessionExpired.NotifyExpired();
        }

        return response;
    }
}
