namespace Cards.Api.Domain;

public interface ICustomerCardsRepository
{
    Task AddAsync(CustomerCards cards, CancellationToken ct);
    Task<CustomerCards?> GetByCustomerIdAsync(Guid customerId, CancellationToken ct);
}
