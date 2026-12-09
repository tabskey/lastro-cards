using Cards.Api.Domain;

using MongoDB.Bson;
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

    // Single atomic update: the size check and the push happen together, so concurrent requests cannot pass maxCards.
    public async Task<bool> TryAddCardAsync(Guid customerId, Card card, CancellationToken ct)
    {
        var filter = new BsonDocument
        {
            { "_id", new BsonBinaryData(customerId, GuidRepresentation.Standard) },
            { "$expr", new BsonDocument("$lt", new BsonArray { new BsonDocument("$size", "$cards"), "$maxCards" }) },
        };
        var update = Builders<CustomerCards>.Update.Push(c => c.Cards, card);
        var result = await Collection.UpdateOneAsync(new BsonDocumentFilterDefinition<CustomerCards>(filter), update, cancellationToken: ct);
        return result.ModifiedCount == 1;
    }
}
