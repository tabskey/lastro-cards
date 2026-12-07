using MongoDB.Driver;

namespace Cards.Api.Infrastructure;

public sealed class MongoIndexInitializer(IMongoDatabase db, ILogger<MongoIndexInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        try
        {
            await db.GetCollection<Cards.Api.Domain.CustomerCards>(CustomerCardsRepository.CollectionName)
                .Indexes.CreateOneAsync(CustomerCardsRepository.ProposalIdUniqueIndex, cancellationToken: ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Keep the app up so /health reports the database as Unhealthy; the message may carry the connection string, so only the type is logged.
            logger.LogWarning("Could not create MongoDB indexes: {ErrorType}", ex.GetType().Name);
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
