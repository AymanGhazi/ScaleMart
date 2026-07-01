namespace Shopping.Web.Models.Management;

public sealed record RegisterUserRequest(
    string Username,
    string Email,
    string FirstName,
    string LastName,
    string Password,
    string ConfirmPassword);

public sealed record RegisterUserResponse(string UserId, string Username, string Email);

/// <summary>POST /api/management/users/profile/password</summary>
public sealed record ChangePasswordRequest(string NewPassword, string ConfirmPassword);

/// <summary>Mirrors Management.API's UserDto returned from /users/profile.</summary>
public sealed record UserProfileDto(
    string Id,
    string Username,
    string Email,
    string? FirstName,
    string? LastName,
    bool Enabled,
    DateTimeOffset? CreatedAt,
    IReadOnlyList<string> Roles)
{
    public string FullName
    {
        get
        {
            var parts = new[] { FirstName, LastName }
                .Where(p => !string.IsNullOrWhiteSpace(p));
            var name = string.Join(" ", parts).Trim();
            return string.IsNullOrEmpty(name) ? Username : name;
        }
    }

    public string Initials
    {
        get
        {
            var parts = FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 0) return "?";
            if (parts.Length == 1) return parts[0][0].ToString().ToUpperInvariant();
            return $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant();
        }
    }
}
