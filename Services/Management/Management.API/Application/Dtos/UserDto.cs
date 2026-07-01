namespace Management.API.Application.Dtos;

public sealed record UserDto(
    string Id,
    string Username,
    string Email,
    string? FirstName,
    string? LastName,
    bool Enabled,
    DateTimeOffset? CreatedAt,
    IReadOnlyList<string> Roles);

public sealed record RoleDto(string Name, string? Description);
