using Cards.Api.Domain;

using Lastro.Contracts;

using MassTransit;

namespace Cards.Api.Features.IssueCards;

public sealed class PropostaGeradaConsumer(
    ICustomerCardsRepository repository, CardNumberGenerator generator, TimeProvider clock,
    ILogger<PropostaGeradaConsumer> logger) : IConsumer<PropostaGerada>
{
    public async Task Consume(ConsumeContext<PropostaGerada> context)
    {
        var m = context.Message;
        if (m.Status != ProposalStatus.Approved)
        {
            logger.LogInformation("Proposal {ProposalId} for customer {CustomerId} denied; no cards issued", m.ProposalId, m.CustomerId);
            return;
        }

        var existing = await repository.FindByCustomerOrProposalAsync(m.CustomerId, m.ProposalId, context.CancellationToken);
        switch (CustomerCards.Decide(m.CustomerId, m.ProposalId, existing))
        {
            case IssuanceDecision.Issue:
                var cards = CustomerCards.IssueFrom(
                    m.CustomerId, m.ProposalId, m.CustomerName, m.MaxCards, m.LimitPerCard, generator, clock);
                await repository.AddAsync(cards, context.CancellationToken);
                logger.LogInformation("Issued {Count} cards for customer {CustomerId} from proposal {ProposalId}",
                    cards.Cards.Count, m.CustomerId, m.ProposalId);
                break;
            case IssuanceDecision.Duplicate:
                logger.LogInformation("Proposal {ProposalId} for customer {CustomerId} already processed; ignoring", m.ProposalId, m.CustomerId);
                break;
            default:
                logger.LogError("Proposal {ProposalId} conflicts with existing cards for customer {CustomerId}", m.ProposalId, m.CustomerId);
                throw new InconsistentProposalException(m.CustomerId, m.ProposalId);
        }
    }
}
