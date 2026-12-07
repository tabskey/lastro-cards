namespace Cards.Api.Features.GetCustomerCards;

public static class GetCustomerCardsEndpoint
{
    public static IEndpointRouteBuilder MapGetCustomerCards(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/cartoes/{clienteId:guid}",
                (Guid clienteId, GetCustomerCardsHandler handler, CancellationToken ct) => handler.HandleAsync(clienteId, ct))
            .WithName("GetCustomerCards")
            .Produces<CustomerCardsResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);
        return app;
    }
}
