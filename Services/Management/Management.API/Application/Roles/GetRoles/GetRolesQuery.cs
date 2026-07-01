namespace Management.API.Application.Roles.GetRoles;

public sealed record GetRolesQuery() : IQuery<IReadOnlyList<RoleDto>>;

public sealed class GetRolesQueryHandler(
    IKeycloakUserService users,
    ILogger<GetRolesQueryHandler> logger)
    : IQueryHandler<GetRolesQuery, IReadOnlyList<RoleDto>>
{
    public async Task<IReadOnlyList<RoleDto>> Handle(GetRolesQuery query, CancellationToken cancellationToken)
    {
        logger.LogInformation("GetRoles: listing realm roles.");
        return await users.GetRealmRolesAsync(cancellationToken);
    }
}
