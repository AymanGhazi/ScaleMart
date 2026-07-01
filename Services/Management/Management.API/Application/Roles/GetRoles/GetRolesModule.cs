namespace Management.API.Application.Roles.GetRoles;

public sealed class GetRolesModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/roles", async (ISender sender, CancellationToken ct) =>
            Results.Ok(await sender.Send(new GetRolesQuery(), ct)))
            .RequireAuthorization(KeycloakPolicies.RequireAdmin)
            .WithName("GetRoles")
            .WithSummary("List realm roles (admin only).")
            .Produces<IReadOnlyList<RoleDto>>();
    }
}
