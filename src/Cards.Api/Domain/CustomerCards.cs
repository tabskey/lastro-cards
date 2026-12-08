using System.Globalization;

namespace Cards.Api.Domain;

public enum CardStatus { Active }

public enum IssuanceDecision { Issue, Duplicate, Conflict }

public sealed record Card(string Last4, string HolderName, string Expiry, decimal Limit, CardStatus Status);

public sealed class CustomerCards
{
    private CustomerCards(Guid customerId, Guid proposalId, int maxCards, decimal limitPerCard, IReadOnlyList<Card> cards)
    {
        CustomerId = customerId;
        ProposalId = proposalId;
        MaxCards = maxCards;
        LimitPerCard = limitPerCard;
        Cards = cards;
    }

    public Guid CustomerId { get; }
    public Guid ProposalId { get; }
    public int MaxCards { get; }
    public decimal LimitPerCard { get; }
    public IReadOnlyList<Card> Cards { get; }

    public static CustomerCards IssueFrom(
        Guid customerId, Guid proposalId, string holderName, int maxCards, decimal limitPerCard,
        CardNumberGenerator generator, TimeProvider clock)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCards, 1);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(limitPerCard, 0m);

        var expiry = clock.GetUtcNow().AddYears(5).ToString("MM/yy", CultureInfo.InvariantCulture);
        // Only the first card is issued; the rest are requested on demand (POST /cartoes/{clienteId}).
        IReadOnlyList<Card> cards = [new Card(generator.Generate().Last4, holderName, expiry, limitPerCard, CardStatus.Active)];
        return new CustomerCards(customerId, proposalId, maxCards, limitPerCard, cards);
    }

    public static IssuanceDecision Decide(Guid customerId, Guid proposalId, CustomerCards? existing) =>
        existing is null ? IssuanceDecision.Issue
        : existing.CustomerId == customerId && existing.ProposalId == proposalId ? IssuanceDecision.Duplicate
        : IssuanceDecision.Conflict;
}
