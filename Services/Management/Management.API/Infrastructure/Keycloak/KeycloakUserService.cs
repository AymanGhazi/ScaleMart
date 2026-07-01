using System.Net;
using System.Text.RegularExpressions;
using BuildingBlocks.Exceptions;
using Keycloak.Http.Api;
using Keycloak.Http.Client;
using Keycloak.Http.Model;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;

namespace Management.API.Infrastructure.Keycloak;

/// <summary>
/// Implementation of <see cref="IKeycloakUserService"/> backed by the generated
/// <c>Keycloak.Http</c> Admin REST API clients.
///
/// Each public method follows the same shape:
///   1. open a session via <see cref="IKeycloakAdminClient"/>,
///   2. call one or more typed API methods,
///   3. translate <see cref="ApiException"/>s into application-level errors.
/// </summary>
public sealed class KeycloakUserService(
    IKeycloakAdminClient admin,
    IOptions<KeycloakAdminOptions> adminOptions,
    IOptions<KeycloakRealmOptions> realmOptions,
    ILogger<KeycloakUserService> logger) : IKeycloakUserService
{
    private string Realm => realmOptions.Value.Realm;

    // ── Register ───────────────────────────────────────────────────────────────
    public async Task<RegisterUserResultDto> RegisterCustomerAsync(
        RegisterUserDto request, CancellationToken ct)
    {
        var api = await admin.ConnectAsync(ct);
        var settings = adminOptions.Value;

        var userId  = await CreateUserAsync(api.Users, request, settings, ct);
        var role    = await GetRoleAsync(api.Roles, settings.DefaultCustomerRoleName, ct);
        await AssignRoleAsync(api.RoleMappings, userId, role, ct);

        logger.LogInformation("Keycloak: registered user '{Username}' (id={UserId}).", request.Username, userId);
        return new RegisterUserResultDto(userId, request.Username, request.Email);
    }

    private async Task<string> CreateUserAsync(
        IUsersApi users, RegisterUserDto request, KeycloakAdminOptions settings, CancellationToken ct)
    {
        var rep = new UserRepresentation(
            username: request.Username,
            email: request.Email,
            firstName: request.FirstName,
            lastName: request.LastName,
            enabled: true,
            emailVerified: true,
            requiredActions: [settings.UpdatePasswordRequiredAction],
            credentials: [new CredentialRepresentation(type: "password", value: request.Password, temporary: false)]);

        ApiResponse<object> response;
        try
        {
            response = await users.RealmUsersPostWithHttpInfoAsync(Realm, rep, ct);
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.Conflict)
        {
            throw new BadRequestException($"User '{request.Username}' or email '{request.Email}' already exists.");
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.Forbidden)
        {
            throw Forbidden("CreateUser", ex);
        }

        // Keycloak returns 201 Created on success; DefaultExceptionFactory only throws for 4xx/5xx
        // so this is the normal success path. The new user's ID is in the Location header.
        if (response.StatusCode != HttpStatusCode.Created)
            throw new InvalidOperationException(
                $"Keycloak user creation returned unexpected status {(int)response.StatusCode}.");

        var location = response.Headers.TryGetValue("Location", out var locs) ? locs.FirstOrDefault() : null;
        var userId   = location?[(location.LastIndexOf('/') + 1)..];

        return string.IsNullOrEmpty(userId)
            ? throw new InvalidOperationException("Keycloak created the user but did not return a Location header.")
            : userId;
    }

    private async Task<RoleRepresentation> GetRoleAsync(IRolesApi roles, string roleName, CancellationToken ct)
    {
        var role = await Execute("GetRealmRole",
            () => roles.RealmRolesRoleNameGetAsync(Realm, roleName, ct),
            onNotFound: () => (RoleRepresentation?)null);

        return role
            ?? throw new InvalidOperationException(
                $"Realm role '{roleName}' is not defined in Keycloak; cannot finish registration.");
    }

    private async Task AssignRoleAsync(
        IRoleMapperApi mappings, string userId, RoleRepresentation role, CancellationToken ct)
    {
        try
        {
            await mappings.RealmUsersIdRoleMappingsRealmPostAsync(Realm, userId, [role], ct);
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.Forbidden)
        {
            throw Forbidden("AssignRealmRole", ex);
        }
    }

    // ── Delete (id first, username fallback) ───────────────────────────────────
    public async Task<bool> DeleteUserAsync(string? userId, string? username, CancellationToken ct)
    {
        var api = await admin.ConnectAsync(ct);

        if (!string.IsNullOrWhiteSpace(userId) && await TryDeleteByIdAsync(api.Users, userId, ct))
            return true;

        if (string.IsNullOrWhiteSpace(username))
            return false;

        var resolvedId = await FindUserIdByUsernameAsync(api.Users, username, ct);
        if (resolvedId is null)
        {
            logger.LogWarning("Keycloak: no user found for username '{Username}' (nothing to delete).", username);
            return true;
        }

        return await TryDeleteByIdAsync(api.Users, resolvedId, ct);
    }

    private async Task<bool> TryDeleteByIdAsync(IUsersApi users, string userId, CancellationToken ct)
    {
        try
        {
            await users.RealmUsersIdDeleteAsync(Realm, userId, ct);
            logger.LogInformation("Keycloak: deleted user id={UserId}.", userId);
            return true;
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.NotFound)
        {
            logger.LogInformation("Keycloak: user id={UserId} not found (already removed).", userId);
            return true;
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.Forbidden)
        {
            throw Forbidden("DeleteUser", ex);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Keycloak: failed to delete user id={UserId}.", userId);
            return false;
        }
    }

    private async Task<string?> FindUserIdByUsernameAsync(IUsersApi users, string username, CancellationToken ct)
    {
        try
        {
            var raw = await users.RealmUsersGetAsync(
                realm: Realm, username: username, exact: true, first: 0, max: 5, cancellationToken: ct) ?? [];

            return raw
                .Select(d => Deserialize<UserRepresentation>(d))
                .Where(u => string.Equals(u.Username, username, StringComparison.Ordinal))
                .Select(u => u.Id)
                .FirstOrDefault(id => !string.IsNullOrEmpty(id));
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.Forbidden)
        {
            throw Forbidden("FindUserByUsername", ex);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Keycloak: lookup by username '{Username}' failed.", username);
            return null;
        }
    }

    // ── Password reset ────────────────────────────────────────────────────────
    public async Task SendPasswordResetEmailAsync(string userId, CancellationToken ct)
    {
        var api = await admin.ConnectAsync(ct);

        try
        {
            await api.Users.RealmUsersIdExecuteActionsEmailPutAsync(
                Realm, userId, ["UPDATE_PASSWORD"], cancellationToken: ct);

            logger.LogInformation("Keycloak: sent password-reset email for user id={UserId}.", userId);
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.NotFound)
        {
            throw new BadRequestException($"User '{userId}' not found in Keycloak.");
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.Forbidden)
        {
            throw Forbidden("SendPasswordResetEmail", ex);
        }
    }

    /// <inheritdoc />
    public async Task SetPasswordAsync(string userId, string newPassword, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ValidatePasswordComposition(newPassword);

        var api = await admin.ConnectAsync(ct);
        var cred = new CredentialRepresentation(
            type: "password",
            value: newPassword,
            temporary: false);

        try
        {
            await api.Users.RealmUsersIdResetPasswordPutAsync(Realm, userId, cred, ct);
            logger.LogInformation("Keycloak: password updated via Admin API for user id={UserId}.", userId);
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.NotFound)
        {
            throw new ArgumentException($"User '{userId}' not found in Keycloak.");
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.Forbidden)
        {
            throw Forbidden("SetPassword", ex);
        }
    }

    private static void ValidatePasswordComposition(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
            throw new ArgumentException("Password must be at least 8 characters.");

        if (!Regex.IsMatch(password, @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$"))
            throw new ArgumentException("Password must include upper, lower and a digit.");
    }

    // ── Queries ────────────────────────────────────────────────────────────────
    public async Task<IReadOnlyList<UserDto>> GetUsersAsync(
        string? search, int first, int max, CancellationToken ct)
    {
        var api = await admin.ConnectAsync(ct);
        var clampedMax = Math.Clamp(max, 1, 200);

        var raw = await Execute("GetUsers",
            () => api.Users.RealmUsersGetAsync(
                realm: Realm,
                first: first,
                max: clampedMax,
                search: string.IsNullOrWhiteSpace(search) ? null : search,
                cancellationToken: ct));

        var users = (raw ?? []).Select(d => Deserialize<UserRepresentation>(d)).ToList();
        var result = new List<UserDto>(users.Count);
        foreach (var u in users.Where(u => !string.IsNullOrEmpty(u.Id)))
        {
            var roles = await LoadRealmRoleNamesAsync(api.RoleMappings, u.Id!, ct);
            result.Add(ToDto(u, roles));
        }
        return result;
    }

    public async Task<UserDto?> GetUserByIdAsync(string id, CancellationToken ct)
    {
        var api = await admin.ConnectAsync(ct);

        var user = await Execute("GetUserById",
            () => api.Users.RealmUsersIdGetAsync(Realm, id, ct),
            onNotFound: () => (UserRepresentation?)null);

        if (user is null) return null;

        var roles = await LoadRealmRoleNamesAsync(api.RoleMappings, id, ct);
        return ToDto(user, roles);
    }

    public async Task<IReadOnlyList<RoleDto>> GetRealmRolesAsync(CancellationToken ct)
    {
        var api = await admin.ConnectAsync(ct);

        var raw = await Execute("GetRealmRoles",
            () => api.Roles.RealmRolesGetAsync(Realm, cancellationToken: ct));

        return (raw ?? [])
            .Select(d => Deserialize<RoleRepresentation>(d))
            .Where(r => !string.IsNullOrEmpty(r.Name))
            .Select(r => new RoleDto(r.Name!, r.Description))
            .ToList();
    }

    // ── Helpers ────────────────────────────────────────────────────────────────
    private async Task<IReadOnlyList<string>> LoadRealmRoleNamesAsync(
        IRoleMapperApi mappings, string userId, CancellationToken ct)
    {
        try
        {
            var raw = await mappings.RealmUsersIdRoleMappingsRealmGetAsync(Realm, userId, ct) ?? [];
            return raw
                .Select(d => Deserialize<RoleRepresentation>(d))
                .Select(r => r.Name ?? "")
                .Where(n => !string.IsNullOrEmpty(n))
                .ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Keycloak: could not load realm roles for user {UserId}.", userId);
            return [];
        }
    }

    /// <summary>
    /// Runs a Keycloak Admin call and translates the common HTTP failures into application-level
    /// errors. Forbidden (403) is always rethrown as a setup-instruction error.
    /// </summary>
    private async Task<T> Execute<T>(
        string operation,
        Func<Task<T>> action,
        Func<Exception>? onConflict = null,
        Func<T>? onNotFound = null)
    {
        try
        {
            return await action();
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.Conflict && onConflict is not null)
        {
            logger.LogWarning("Keycloak [{Op}] returned 409 Conflict.", operation);
            throw onConflict();
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.NotFound && onNotFound is not null)
        {
            logger.LogInformation("Keycloak [{Op}] returned 404 Not Found.", operation);
            return onNotFound();
        }
        catch (ApiException ex) when (ex.ErrorCode == (int)HttpStatusCode.Forbidden)
        {
            throw Forbidden(operation, ex);
        }
    }

    private InvalidOperationException Forbidden(string operation, Exception inner)
    {
        var clientId = realmOptions.Value.Resource;
        logger.LogError(inner,
            "Keycloak [{Op}] returned 403 Forbidden. Fix: Keycloak Admin Console → Clients → {ClientId} → " +
            "Service Account Roles → assign manage-users, view-users, query-users, query-roles from realm-management.",
            operation, clientId);

        return new InvalidOperationException(
            $"Keycloak Admin API returned 403 Forbidden for '{operation}'. " +
            $"Service account '{clientId}' is missing realm-management roles — see logs.");
    }

    /// <summary>The generated client returns <c>List&lt;Dictionary&lt;string, object&gt;&gt;</c> for list endpoints;
    /// round-trip through Newtonsoft to get the typed representation back.</summary>
    private static T Deserialize<T>(Dictionary<string, object> dict) =>
        JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(dict))
        ?? throw new InvalidOperationException($"Keycloak: failed to deserialize {typeof(T).Name}.");

    private static UserDto ToDto(UserRepresentation u, IReadOnlyList<string> roles) =>
        new(u.Id ?? "",
            u.Username ?? "",
            u.Email ?? "",
            u.FirstName,
            u.LastName,
            u.Enabled,
            u.CreatedTimestamp == 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds(u.CreatedTimestamp),
            roles);
}
