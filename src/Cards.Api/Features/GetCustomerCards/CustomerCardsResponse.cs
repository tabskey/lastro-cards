namespace Cards.Api.Features.GetCustomerCards;

public sealed record CardResponse(string MaskedNumber, string Expiry, decimal Limit, string Status)
{
    public static CardResponse From(Domain.Card c) =>
        new($"**** **** **** {c.Last4}", c.Expiry, c.Limit, c.Status.ToString());
}

public sealed record CustomerCardsResponse(
    Guid CustomerId, int MaxCards, decimal LimitPerCard, IReadOnlyList<CardResponse> Cards, int RemainingCards);
