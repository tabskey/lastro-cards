namespace Cards.Api.Domain;

public sealed class InconsistentProposalException(Guid customerId, Guid proposalId)
    : Exception($"Inconsistent proposal {proposalId} for customer {customerId}.")
{
    public Guid CustomerId { get; } = customerId;
    public Guid ProposalId { get; } = proposalId;
}
