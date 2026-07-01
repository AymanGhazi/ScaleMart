namespace Management.API.Application.Abstractions;

/// <summary>Thin abstraction over the Keycloak Admin REST API used by Management.API.</summary>
public interface IKeycloakUserService
{
    Task<RegisterUserResultDto> RegisterCustomerAsync(RegisterUserDto request, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a Keycloak user. Tries <paramref name="userId"/> first; if that fails
    /// (or the id is missing), looks up an exact-match user by <paramref name="username"/>
    /// and deletes that one. Returns <c>true</c> when the user is gone (or never existed).
    /// </summary>
    Task<bool> DeleteUserAsync(string? userId, string? username, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserDto>> GetUsersAsync(string? search, int first, int max, CancellationToken cancellationToken);

    Task<UserDto?> GetUserByIdAsync(string id, CancellationToken cancellationToken);

    Task<IReadOnlyList<RoleDto>> GetRealmRolesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Triggers a Keycloak "UPDATE_PASSWORD" required-action email for <paramref name="userId"/>.
    /// The user receives an email with a secure link to set a new password.
    /// </summary>
    Task SendPasswordResetEmailAsync(string userId, CancellationToken cancellationToken);

    /// <summary>Sets the user's password via Keycloak Admin <c>PUT …/users/{id}/reset-password</c> (service account).</summary>
    Task SetPasswordAsync(string userId, string newPassword, CancellationToken cancellationToken);
}
