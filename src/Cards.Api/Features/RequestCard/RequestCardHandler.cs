using System.Globalization;

using Cards.Api.Domain;
using Cards.Api.Features.GetCustomerCards;

namespace Cards.Api.Features.RequestCard;

public sealed class RequestCardHandler(
    ICustomerCardsRepository repository, CardNumberGenerator generator, TimeProvider clock, ILogger<RequestCardHandler> logger)
{
    public async Task<IResult> HandleAsync(Guid customerId, CancellationToken ct)
    {
        var existing = await repository.GetByCustomerIdAsync(customerId, ct);
        if (existing is null)
        {
            return TypedResults.NotFound();
        }

        if (existing.Cards.Count >= existing.MaxCards)
        {
            return MaxReached(customerId);
        }

        var card = new Card(
            generator.Generate().Last4,
            existing.Cards[0].HolderName,
            clock.GetUtcNow().AddYears(5).ToString("MM/yy", CultureInfo.InvariantCulture),
            existing.LimitPerCard,
            CardStatus.Active);

        // The pre-check above is only a fast path; the atomic update is what enforces the maximum.
        if (!await repository.TryAddCardAsync(customerId, card, ct))
        {
            return MaxReached(customerId);
        }

        logger.LogInformation("Additional card issued for customer {CustomerId}", customerId);
        return TypedResults.Created($"/api/v1/cartoes/{customerId}", CardResponse.From(card));
    }

    private IResult MaxReached(Guid customerId)
    {
        logger.LogInformation("Card request rejected for customer {CustomerId}: maximum reached", customerId);
        return TypedResults.Problem(
            title: "Maximum cards reached", detail: "The customer already has the maximum number of cards.",
            statusCode: StatusCodes.Status409Conflict);
    }
}
