namespace Cards.Api.Domain;

public interface ICustomerCardsRepository
{
    Task AddAsync(CustomerCards cards, CancellationToken ct);
    Task<CustomerCards?> FindByCustomerOrProposalAsync(Guid customerId, Guid proposalId, CancellationToken ct);
    Task<CustomerCards?> GetByCustomerIdAsync(Guid customerId, CancellationToken ct);
    Task<bool> TryAddCardAsync(Guid customerId, Card card, CancellationToken ct);
}
