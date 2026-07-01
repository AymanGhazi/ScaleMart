using Management.API.Infrastructure.Ordering;

namespace Management.API.Application.Users.Register;

/// <summary>Self-service registration command. Always assigns the <c>Customer</c> role and requires password change.</summary>
public sealed record RegisterUserCommand(RegisterUserDto Payload) : ICommand<RegisterUserResultDto>;

public sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator()
    {
        RuleFor(c => c.Payload).NotNull();

        RuleFor(c => c.Payload.Username)
            .NotEmpty().MinimumLength(3).MaximumLength(64)
            .Matches("^[a-zA-Z0-9_.-]+$")
                .WithMessage("Username may contain only letters, digits, '.', '_' and '-'.");

        RuleFor(c => c.Payload.Email)
            .NotEmpty().EmailAddress();

        RuleFor(c => c.Payload.FirstName).NotEmpty().MaximumLength(50);
        RuleFor(c => c.Payload.LastName).NotEmpty().MaximumLength(50);

        RuleFor(c => c.Payload.Password)
            .NotEmpty().MinimumLength(8)
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain a lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.");

        RuleFor(c => c.Payload.ConfirmPassword)
            .Equal(c => c.Payload.Password).WithMessage("Passwords do not match.");
    }
}

public sealed class RegisterUserCommandHandler(
    IKeycloakUserService users,
    IOrderingCustomerRegistrationClient orderingCustomers,
    ILogger<RegisterUserCommandHandler> logger)
    : ICommandHandler<RegisterUserCommand, RegisterUserResultDto>
{
    // Maximum wall-clock time the whole registration may take server-side.
    // Independent of the caller's CancellationToken so a client disconnect
    // does not leave an orphan Keycloak user behind.
    private static readonly TimeSpan RegistrationDeadline = TimeSpan.FromSeconds(60);

    public async Task<RegisterUserResultDto> Handle(RegisterUserCommand command, CancellationToken cancellationToken)
    {
        logger.LogInformation("RegisterUser: starting for username={Username}, email={Email}.",
            command.Payload.Username, command.Payload.Email);

        // CRITICAL: registration is a multi-step orchestration with side-effects.
        // Once Keycloak user creation has been issued, we MUST run through to either
        // success (mirror to Ordering.API) or compensation (delete Keycloak user).
        // We therefore detach from the caller's token here and use a fresh server-side
        // deadline. Without this, a client disconnect mid-flight leaves an orphan user
        // because compensation itself would be cancelled too.
        using var cts = new CancellationTokenSource(RegistrationDeadline);
        var ct = cts.Token;

        string? createdUserId = null;
        try
        {
            var result = await users.RegisterCustomerAsync(command.Payload, ct);
            createdUserId = result.UserId;
            logger.LogInformation("RegisterUser: created Keycloak user id={UserId}.", result.UserId);

            if (!Guid.TryParse(result.UserId, out var customerId))
            {
                logger.LogWarning(
                    "RegisterUser: Keycloak user id '{UserId}' is not a GUID — rolling back Keycloak user.",
                    result.UserId);
                await CompensateKeycloakUserAsync(result.UserId, command.Payload.Username);
                throw new InvalidOperationException(
                    "Registration failed: Keycloak returned an unexpected user id format.");
            }

            var displayName = $"{command.Payload.FirstName} {command.Payload.LastName}".Trim();
            var mirrored = await orderingCustomers.TryCreateCustomerAsync(
                customerId, displayName, result.Email, ct);

            if (!mirrored)
            {
                logger.LogError(
                    "RegisterUser: Ordering.API rejected customer creation for id={UserId} — rolling back Keycloak user.",
                    result.UserId);
                await CompensateKeycloakUserAsync(result.UserId, command.Payload.Username);
                throw new InvalidOperationException(
                    "Registration failed: could not create the customer record. Please try again.");
            }

            logger.LogInformation(
                "RegisterUser: completed successfully for username={Username}, id={UserId}.",
                command.Payload.Username, result.UserId);
            return result;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "RegisterUser: failed for username={Username}.", command.Payload.Username);

            // Only compensate if there is something to compensate. If Keycloak user
            // creation itself failed, createdUserId is still null and we look up by
            // username (covers the case where Keycloak created the user but the response
            // never reached us, e.g. a network blip after POST).
            await CompensateKeycloakUserAsync(createdUserId, command.Payload.Username);
            throw;
        }
    }

    /// <summary>
    /// Best-effort rollback. Always runs with <see cref="CancellationToken.None"/> because
    /// the caller's cancellation is typically WHY we are compensating in the first place.
    /// </summary>
    private async Task CompensateKeycloakUserAsync(string? userId, string username)
    {
        logger.LogWarning(
            "RegisterUser compensation: deleting Keycloak user id={UserId} username={Username}.",
            userId, username);

        try
        {
            var deleted = await users.DeleteUserAsync(userId, username, CancellationToken.None);
            if (!deleted)
                logger.LogCritical(
                    "RegisterUser compensation FAILED: Keycloak user id={UserId} username={Username} " +
                    "could not be deleted and may be left as an orphan. Manual cleanup required.",
                    userId, username);
        }
        catch (Exception cleanupEx)
        {
            logger.LogCritical(cleanupEx,
                "RegisterUser compensation threw: Keycloak user id={UserId} username={Username} " +
                "may be left as an orphan. Manual cleanup required.",
                userId, username);
        }
    }
}
