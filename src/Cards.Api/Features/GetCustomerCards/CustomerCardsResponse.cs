namespace Cards.Api.Features.GetCustomerCards;

public sealed record CardResponse(string MaskedNumber, string Expiry, decimal Limit, string Status);

public sealed record CustomerCardsResponse(
    Guid CustomerId, int MaxCards, decimal LimitPerCard, IReadOnlyList<CardResponse> Cards);
