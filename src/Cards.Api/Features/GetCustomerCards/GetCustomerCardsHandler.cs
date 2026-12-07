using Cards.Api.Domain;

namespace Cards.Api.Features.GetCustomerCards;

public sealed class GetCustomerCardsHandler(ICustomerCardsRepository repository)
{
    public async Task<IResult> HandleAsync(Guid customerId, CancellationToken ct)
    {
        var customerCards = await repository.GetByCustomerIdAsync(customerId, ct);
        if (customerCards is null)
        {
            return TypedResults.NotFound();
        }

        var cards = customerCards.Cards
            .Select(c => new CardResponse($"**** **** **** {c.Last4}", c.Expiry, c.Limit, c.Status.ToString()))
            .ToList();
        return TypedResults.Ok(new CustomerCardsResponse(
            customerCards.CustomerId, customerCards.MaxCards, customerCards.LimitPerCard, cards));
    }
}
