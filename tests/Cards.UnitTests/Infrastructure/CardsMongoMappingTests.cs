using Cards.Api.Domain;
using Cards.Api.Infrastructure;

using Lastro.Contracts;

using Microsoft.Extensions.Time.Testing;

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cards.UnitTests.Infrastructure;

public class CardsMongoMappingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private static CustomerCards Issued()
    {
        var proposal = new PropostaGerada(Guid.NewGuid(), Guid.NewGuid(), "Maria Silva", 700,
            ProposalStatus.Approved, 2, 5000m, Now);
        return CustomerCards.IssueFrom(proposal, new CardNumberGenerator(new Random(1)), new FakeTimeProvider(Now));
    }

    [Fact]
    public void ToBsonDocument_AfterRegister_UsesCustomerIdAsStandardUuidId()
    {
        // Arrange
        CardsMongoMapping.Register();
        var sut = Issued();

        // Act
        var doc = sut.ToBsonDocument();

        // Assert
        Assert.Equal(BsonBinarySubType.UuidStandard, doc["_id"].AsBsonBinaryData.SubType);
        Assert.Equal(sut.CustomerId, doc["_id"].AsGuid);
        Assert.False(doc.Contains("customerId"));
    }

    [Fact]
    public void ToBsonDocument_AfterRegister_MatchesDocumentShape()
    {
        // Arrange
        CardsMongoMapping.Register();
        var sut = Issued();

        // Act
        var doc = sut.ToBsonDocument();

        // Assert
        Assert.Equal(sut.ProposalId, doc["proposalId"].AsGuid);
        Assert.Equal(BsonBinarySubType.UuidStandard, doc["proposalId"].AsBsonBinaryData.SubType);
        Assert.Equal(2, doc["maxCards"].AsInt32);
        Assert.Equal(BsonType.Decimal128, doc["limitPerCard"].BsonType);
        Assert.Equal(5000m, doc["limitPerCard"].ToDecimal());
        var cards = doc["cards"].AsBsonArray;
        Assert.Equal(2, cards.Count);
        Assert.All(cards, c =>
        {
            var card = c.AsBsonDocument;
            Assert.Equal(
                new[] { "expiry", "holderName", "last4", "limit", "status" },
                card.Names.OrderBy(n => n, StringComparer.Ordinal));
            Assert.Equal(4, card["last4"].AsString.Length);
            Assert.Equal("Active", card["status"].AsString);
            Assert.Equal(BsonType.Decimal128, card["limit"].BsonType);
        });
    }

    [Fact]
    public void ToBsonDocument_AfterRegister_NeverStoresFullCardNumber()
    {
        // Arrange
        CardsMongoMapping.Register();
        var sut = Issued();

        // Act
        var doc = sut.ToBsonDocument();

        // Assert
        var strings = doc["cards"].AsBsonArray
            .SelectMany(c => c.AsBsonDocument.Values)
            .Where(v => v.IsString)
            .Select(v => v.AsString);
        Assert.DoesNotContain(strings, s => s.Count(char.IsDigit) >= 13);
    }

    [Fact]
    public void Deserialize_RoundTrip_RestoresAllValues()
    {
        // Arrange
        CardsMongoMapping.Register();
        var original = Issued();
        var doc = original.ToBsonDocument();

        // Act
        var result = BsonSerializer.Deserialize<CustomerCards>(doc);

        // Assert
        Assert.Equal(original.CustomerId, result.CustomerId);
        Assert.Equal(original.ProposalId, result.ProposalId);
        Assert.Equal(original.MaxCards, result.MaxCards);
        Assert.Equal(original.LimitPerCard, result.LimitPerCard);
        Assert.Equal(original.Cards, result.Cards);
    }

    [Fact]
    public void Register_CalledTwice_DoesNotThrow()
    {
        // Arrange
        CardsMongoMapping.Register();

        // Act
        var act = CardsMongoMapping.Register;

        // Assert
        var ex = Record.Exception(act);
        Assert.Null(ex);
    }

    [Fact]
    public void ProposalIdUniqueIndex_Definition_IsUniqueAscendingNamedIndex()
    {
        // Arrange
        CardsMongoMapping.Register();

        // Act
        var index = CustomerCardsRepository.ProposalIdUniqueIndex;
        var key = index.Keys.Render(new RenderArgs<CustomerCards>(
            BsonSerializer.LookupSerializer<CustomerCards>(), BsonSerializer.SerializerRegistry));

        // Assert
        Assert.True(index.Options.Unique);
        Assert.Equal("ux_proposalId", index.Options.Name);
        Assert.Equal(new BsonDocument("proposalId", 1), key);
    }
}
