using Cards.Api.Domain;
using Cards.Api.Infrastructure;

using Microsoft.Extensions.Time.Testing;

using MongoDB.Driver;

using Testcontainers.MongoDb;

namespace Cards.UnitTests.Infrastructure;

public sealed class MongoFixture : IAsyncLifetime
{
    private readonly MongoDbContainer _container = new MongoDbBuilder("docker.io/mongo:8.0").Build();

    public IMongoClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        CardsMongoMapping.Register();
        Client = new MongoClient(_container.GetConnectionString());
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();
}

public class CustomerCardsRepositoryConcurrencyTests(MongoFixture mongo) : IClassFixture<MongoFixture>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private static Card NewCard(string last4) => new(last4, "Maria Silva", "12/31", 5000m, CardStatus.Active);

    private static CustomerCards Stored(int maxCards) =>
        CustomerCards.IssueFrom(Guid.NewGuid(), Guid.NewGuid(), "Maria Silva", maxCards, 5000m,
            new CardNumberGenerator(new SeededDigitSource(42)), new FakeTimeProvider(Now));

    private async Task<CustomerCardsRepository> NewRepositoryAsync()
    {
        var db = mongo.Client.GetDatabase($"cards_{Guid.NewGuid():N}");
        await db.GetCollection<CustomerCards>(CustomerCardsRepository.CollectionName)
            .Indexes.CreateOneAsync(CustomerCardsRepository.ProposalIdUniqueIndex);
        return new CustomerCardsRepository(db);
    }

    [Fact]
    public async Task TryAddCardAsync_ParallelRequestsWithOneSlotLeft_ExactlyOneSucceedsAndMaxIsNotExceeded()
    {
        // Arrange
        var repo = await NewRepositoryAsync();
        var stored = Stored(maxCards: 2);
        await repo.AddAsync(stored, CancellationToken.None);

        // Act
        var results = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(i => Task.Run(() => repo.TryAddCardAsync(stored.CustomerId, NewCard($"{1000 + i}"), CancellationToken.None))));

        // Assert
        Assert.Equal(1, results.Count(r => r));
        var after = await repo.GetByCustomerIdAsync(stored.CustomerId, CancellationToken.None);
        Assert.Equal(2, after!.Cards.Count);
    }

    [Fact]
    public async Task TryAddCardAsync_SlotAvailable_ReturnsTrueAndAppendsCard()
    {
        // Arrange
        var repo = await NewRepositoryAsync();
        var stored = Stored(maxCards: 2);
        await repo.AddAsync(stored, CancellationToken.None);

        // Act
        var added = await repo.TryAddCardAsync(stored.CustomerId, NewCard("4321"), CancellationToken.None);

        // Assert
        Assert.True(added);
        var after = await repo.GetByCustomerIdAsync(stored.CustomerId, CancellationToken.None);
        Assert.Equal([stored.Cards[0].Last4, "4321"], after!.Cards.Select(c => c.Last4));
    }

    [Fact]
    public async Task TryAddCardAsync_AlreadyAtMax_ReturnsFalseAndChangesNothing()
    {
        // Arrange
        var repo = await NewRepositoryAsync();
        var stored = Stored(maxCards: 1);
        await repo.AddAsync(stored, CancellationToken.None);

        // Act
        var added = await repo.TryAddCardAsync(stored.CustomerId, NewCard("4321"), CancellationToken.None);

        // Assert
        Assert.False(added);
        var after = await repo.GetByCustomerIdAsync(stored.CustomerId, CancellationToken.None);
        Assert.Equal(stored.Cards.Select(c => c.Last4), after!.Cards.Select(c => c.Last4));
    }

    [Fact]
    public async Task TryAddCardAsync_UnknownCustomer_ReturnsFalse()
    {
        // Arrange
        var repo = await NewRepositoryAsync();

        // Act
        var added = await repo.TryAddCardAsync(Guid.NewGuid(), NewCard("4321"), CancellationToken.None);

        // Assert
        Assert.False(added);
    }
}
