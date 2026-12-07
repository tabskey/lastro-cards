using System.Globalization;

using Lastro.Contracts;

namespace Cards.Api.Domain;

public enum CardStatus { Active }

public sealed record Card(string Last4, string HolderName, string Expiry, decimal Limit, CardStatus Status);

public sealed class CustomerCards
{
    internal CustomerCards(Guid customerId, Guid proposalId, int maxCards, decimal limitPerCard, IReadOnlyList<Card> cards)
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

    public static CustomerCards IssueFrom(PropostaGerada proposal, CardNumberGenerator generator, TimeProvider clock)
    {
        if (proposal.Status != ProposalStatus.Approved)
            throw new InvalidOperationException("Cannot issue cards for a denied proposal.");

        ArgumentOutOfRangeException.ThrowIfLessThan(proposal.MaxCards, 1);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(proposal.LimitPerCard);

        var expiry = clock.GetUtcNow().AddYears(5).ToString("MM/yy", CultureInfo.InvariantCulture);
        var cards = Enumerable.Range(0, proposal.MaxCards)
            .Select(_ => new Card(generator.Generate().Last4, proposal.CustomerName, expiry, proposal.LimitPerCard, CardStatus.Active))
            .ToList();

        return new CustomerCards(proposal.CustomerId, proposal.ProposalId, proposal.MaxCards, proposal.LimitPerCard, cards);
    }
}
