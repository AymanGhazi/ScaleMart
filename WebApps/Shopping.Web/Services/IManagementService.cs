using Refit;
using Shopping.Web.Models.Management;

namespace Shopping.Web.Services;

/// <summary>
/// Refit client for Management.API (proxied through YARP at <c>/api/management</c>).
/// </summary>
public interface IManagementService
{
    [Post("/api/management/users/register")]
    Task<RegisterUserResponse> RegisterAsync([Body] RegisterUserRequest request, CancellationToken cancellationToken = default);

    /// <summary>Returns the authenticated user's own Keycloak profile.</summary>
    [Get("/api/management/users/profile")]
    Task<UserProfileDto> GetMyProfileAsync(CancellationToken cancellationToken = default);

    /// <summary>Sends a Keycloak UPDATE_PASSWORD email to the authenticated user.</summary>
    [Post("/api/management/users/profile/reset-password-email")]
    Task SendPasswordResetEmailAsync(CancellationToken cancellationToken = default);

    /// <summary>Sets password via Keycloak Admin reset-password (authenticated user only).</summary>
    [Post("/api/management/users/profile/password")]
    Task SetPasswordAsync([Body] ChangePasswordRequest request, CancellationToken cancellationToken = default);
}
