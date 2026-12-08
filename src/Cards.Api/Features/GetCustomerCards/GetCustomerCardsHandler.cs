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
            .Select(CardResponse.From)
            .ToList();
        return TypedResults.Ok(new CustomerCardsResponse(
            customerCards.CustomerId, customerCards.MaxCards, customerCards.LimitPerCard, cards,
            customerCards.MaxCards - customerCards.Cards.Count));
    }
}
