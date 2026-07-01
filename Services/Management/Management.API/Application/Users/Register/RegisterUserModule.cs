namespace Management.API.Application.Users.Register;

public sealed class RegisterUserModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("/users/register", async (RegisterUserDto request, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(new RegisterUserCommand(request), ct);
            return Results.Created($"/users/{result.UserId}", result);
        })
        .AllowAnonymous()
        .WithName("RegisterUser")
        .WithSummary("Self-service user registration (assigns Customer role + password change on first login).")
        .Produces<RegisterUserResultDto>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
