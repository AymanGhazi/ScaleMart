namespace Management.API.Application.Users.GetUsers;

public sealed record GetUsersQuery(string? Search, int First, int Max)
    : IQuery<IReadOnlyList<UserDto>>;

public sealed class GetUsersQueryHandler(
    IKeycloakUserService users,
    ILogger<GetUsersQueryHandler> logger)
    : IQueryHandler<GetUsersQuery, IReadOnlyList<UserDto>>
{
    public async Task<IReadOnlyList<UserDto>> Handle(GetUsersQuery query, CancellationToken cancellationToken)
    {
        logger.LogInformation("GetUsers: search='{Search}', first={First}, max={Max}.",
            query.Search, query.First, query.Max);
        return await users.GetUsersAsync(query.Search, query.First, query.Max, cancellationToken);
    }
}
