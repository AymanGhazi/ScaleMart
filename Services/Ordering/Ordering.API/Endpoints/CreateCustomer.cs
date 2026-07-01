using Ordering.Application.Customers.Commands.CreateCustomer;

namespace Ordering.API.Endpoints;

public sealed record CreateCustomerRequest(Guid CustomerId, string Name, string Email);

public sealed record CreateCustomerResponse(Guid CustomerId, bool Created);

public sealed class CreateCustomer : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("/customers", async (CreateCustomerRequest request, ISender sender) =>
            {
                var result = await sender.Send(new CreateCustomerCommand(
                    request.CustomerId,
                    request.Name,
                    request.Email));

                var body = new CreateCustomerResponse(result.CustomerId, result.Created);
                return result.Created
                    ? Results.Created($"/customers/{result.CustomerId}", body)
                    : Results.Ok(body);
            })
            .AllowAnonymous()
            .WithName("CreateCustomer")
            .Produces<CreateCustomerResponse>(StatusCodes.Status201Created)
            .Produces<CreateCustomerResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .WithSummary("Register customer")
            .WithDescription("Creates a customer row (typically after Keycloak registration). Idempotent by CustomerId.")
            .WithTags("Customers");
    }
}
