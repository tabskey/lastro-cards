using Cards.Api.Domain;

using MongoDB.Driver;

namespace Cards.Api.Infrastructure;

public sealed class CustomerCardsRepository(IMongoDatabase db) : ICustomerCardsRepository
{
    public const string CollectionName = "customer_cards";

    public static CreateIndexModel<CustomerCards> ProposalIdUniqueIndex => new(
        Builders<CustomerCards>.IndexKeys.Ascending(c => c.ProposalId),
        new CreateIndexOptions { Unique = true, Name = "ux_proposalId" });

    private IMongoCollection<CustomerCards> Collection => db.GetCollection<CustomerCards>(CollectionName);

    public Task AddAsync(CustomerCards cards, CancellationToken ct) =>
        Collection.InsertOneAsync(cards, cancellationToken: ct);

    public async Task<CustomerCards?> FindByCustomerOrProposalAsync(Guid customerId, Guid proposalId, CancellationToken ct) =>
        await Collection.Find(c => c.CustomerId == customerId || c.ProposalId == proposalId).FirstOrDefaultAsync(ct);

    public async Task<CustomerCards?> GetByCustomerIdAsync(Guid customerId, CancellationToken ct) =>
        await Collection.Find(c => c.CustomerId == customerId).FirstOrDefaultAsync(ct);
}
