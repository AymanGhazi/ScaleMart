namespace Management.API.Application.Users.Profile;

/// <summary>
/// Self-service endpoints that allow any authenticated user to read their own
/// Keycloak profile, set a new password via Admin API, or request a reset email. No admin role is required.
/// </summary>
public sealed class UserProfileModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // GET /users/profile  →  (via YARP) /api/management/users/profile
        app.MapGet("/users/profile", async (
            ClaimsPrincipal user,
            IKeycloakUserService users,
            CancellationToken ct) =>
        {
            var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
                      ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(sub))
                return Results.Unauthorized();

            var profile = await users.GetUserByIdAsync(sub, ct);
            return profile is null ? Results.NotFound() : Results.Ok(profile);
        })
        .RequireAuthorization()
        .WithName("GetMyProfile")
        .WithSummary("Get the authenticated user's own Keycloak profile.")
        .Produces<UserDto>();

        // POST /users/profile/password  →  /api/management/users/profile/password
        app.MapPost("/users/profile/password", async (
            ClaimsPrincipal user,
            ChangePasswordRequest body,
            IKeycloakUserService users,
            CancellationToken ct) =>
        {
            var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
                      ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(sub))
                return Results.Unauthorized();

            if (string.IsNullOrWhiteSpace(body.NewPassword) || string.IsNullOrWhiteSpace(body.ConfirmPassword))
                throw new ArgumentException("Password and confirmation are required.");

            if (!string.Equals(body.NewPassword, body.ConfirmPassword, StringComparison.Ordinal))
                throw new ArgumentException("Passwords do not match.");

            await users.SetPasswordAsync(sub, body.NewPassword, ct);
            return Results.Ok(new { message = "Password updated." });
        })
        .RequireAuthorization()
        .WithName("SetMyPassword")
        .WithSummary("Set a new password for the authenticated user (Keycloak Admin reset-password).")
        .Produces(StatusCodes.Status200OK);

        // POST /users/profile/reset-password-email  →  /api/management/users/profile/reset-password-email
        app.MapPost("/users/profile/reset-password-email", async (
            ClaimsPrincipal user,
            IKeycloakUserService users,
            CancellationToken ct) =>
        {
            var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
                      ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(sub))
                return Results.Unauthorized();

            await users.SendPasswordResetEmailAsync(sub, ct);
            return Results.Ok(new { message = "Password reset email sent." });
        })
        .RequireAuthorization()
        .WithName("ResetMyPassword")
        .WithSummary("Send a Keycloak UPDATE_PASSWORD email to the authenticated user.")
        .Produces(StatusCodes.Status200OK);
    }
}
