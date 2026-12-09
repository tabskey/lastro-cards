using Cards.Api.Features.GetCustomerCards;
using Cards.Api.Infrastructure.Security;

namespace Cards.Api.Features.RequestCard;

public static class RequestCardEndpoint
{
    public static IEndpointRouteBuilder MapRequestCard(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/cartoes/{clienteId:guid}",
                (Guid clienteId, RequestCardHandler handler, CancellationToken ct) => handler.HandleAsync(clienteId, ct))
            .RequireOwner("clienteId")
            .WithName("RequestCard")
            .Produces<CardResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);
        return app;
    }
}
