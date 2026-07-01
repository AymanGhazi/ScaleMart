namespace Management.API.Application.Dtos;

/// <summary>Authenticated user changes password via Admin API (no email).</summary>
public sealed record ChangePasswordRequest(string NewPassword, string ConfirmPassword);
