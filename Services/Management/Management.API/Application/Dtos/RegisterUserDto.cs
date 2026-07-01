namespace Management.API.Application.Dtos;

/// <summary>Public registration payload from the Blazor frontend (no elevated roles allowed).</summary>
public sealed record RegisterUserDto(
    string Username,
    string Email,
    string FirstName,
    string LastName,
    string Password,
    string ConfirmPassword);

/// <summary>Result of a successful registration. Returns the Keycloak user id for traceability.</summary>
public sealed record RegisterUserResultDto(string UserId, string Username, string Email);
