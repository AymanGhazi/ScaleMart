using Microsoft.AspNetCore.Authorization;

namespace Management.API.Application.Users.GetUsers;

public sealed class GetUsersModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/users", async ([AsParameters] GetUsersRequest request, ISender sender, CancellationToken ct) =>
        {
            var result = await sender.Send(
                new GetUsersQuery(request.Search, request.First ?? 0, request.Max ?? 50), ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(KeycloakPolicies.RequireAdmin)
        .WithName("GetUsers")
        .WithSummary("List Keycloak users (admin only).")
        .Produces<IReadOnlyList<UserDto>>();

        app.MapGet("/users/{id}", async (string id, IKeycloakUserService users, CancellationToken ct) =>
        {
            var user = await users.GetUserByIdAsync(id, ct);
            return user is null ? Results.NotFound() : Results.Ok(user);
        })
        .RequireAuthorization(KeycloakPolicies.RequireAdmin)
        .WithName("GetUserById")
        .Produces<UserDto>()
        .ProducesProblem(StatusCodes.Status404NotFound);
    }

    public sealed record GetUsersRequest(string? Search, int? First, int? Max);
}
