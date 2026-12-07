using Cards.Api.Domain;

using Lastro.Contracts;

using Microsoft.Extensions.Time.Testing;

namespace Cards.UnitTests.Domain;

public class CustomerCardsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private static PropostaGerada Approved(
        int score = 700, int maxCards = 2, decimal limit = 5000m, string name = "Maria Silva") =>
        new(Guid.NewGuid(), Guid.NewGuid(), name, score, ProposalStatus.Approved, maxCards, limit, Now);

    private static CardNumberGenerator Gen(int seed = 42) => new(new Random(seed));

    private static FakeTimeProvider ClockAt(DateTimeOffset at) => new(at);

    [Theory]
    [InlineData(101, 1, 1000)]
    [InlineData(500, 1, 1000)]
    [InlineData(501, 2, 5000)]
    [InlineData(1000, 2, 5000)]
    public void IssueFrom_ApprovedBand_IssuesAllCardsWithEntitlement(int score, int maxCards, int limit)
    {
        // Arrange
        var proposal = Approved(score, maxCards, limit);

        // Act
        var sut = CustomerCards.IssueFrom(proposal, Gen(), ClockAt(Now));

        // Assert
        Assert.Equal(proposal.CustomerId, sut.CustomerId);
        Assert.Equal(proposal.ProposalId, sut.ProposalId);
        Assert.Equal(maxCards, sut.MaxCards);
        Assert.Equal(limit, sut.LimitPerCard);
        Assert.Equal(maxCards, sut.Cards.Count);
        Assert.All(sut.Cards, c => Assert.Equal(limit, c.Limit));
    }

    [Fact]
    public void IssueFrom_Approved_SetsHolderNameAndActiveStatus()
    {
        // Arrange
        var proposal = Approved(name: "Maria Silva");

        // Act
        var sut = CustomerCards.IssueFrom(proposal, Gen(), ClockAt(Now));

        // Assert
        Assert.All(sut.Cards, c =>
        {
            Assert.Equal("Maria Silva", c.HolderName);
            Assert.Equal(CardStatus.Active, c.Status);
        });
    }

    [Theory]
    [InlineData(2026, 12, 7, "12/31")]
    [InlineData(2026, 1, 15, "01/31")]
    public void IssueFrom_Approved_ExpiryIsFiveYearsAheadAsMmYy(int y, int m, int d, string expected)
    {
        // Arrange
        var clock = ClockAt(new DateTimeOffset(y, m, d, 0, 0, 0, TimeSpan.Zero));

        // Act
        var sut = CustomerCards.IssueFrom(Approved(), Gen(), clock);

        // Assert
        Assert.All(sut.Cards, c => Assert.Equal(expected, c.Expiry));
    }

    [Fact]
    public void IssueFrom_Approved_Last4AreFourDigitsFromSeparateGenerations()
    {
        // Arrange
        var reference = Gen(7);
        var expected = new[] { reference.Generate().Last4, reference.Generate().Last4 };

        // Act
        var sut = CustomerCards.IssueFrom(Approved(maxCards: 2), Gen(7), ClockAt(Now));

        // Assert
        Assert.All(sut.Cards, c =>
        {
            Assert.Equal(4, c.Last4.Length);
            Assert.All(c.Last4, ch => Assert.True(char.IsAsciiDigit(ch)));
        });
        Assert.Equal(expected, sut.Cards.Select(c => c.Last4));
    }

    [Fact]
    public void IssueFrom_Denied_ThrowsInvalidOperation()
    {
        // Arrange
        var proposal = Approved() with { Status = ProposalStatus.Denied, MaxCards = 0, LimitPerCard = 0 };

        // Act
        var act = () => CustomerCards.IssueFrom(proposal, Gen(), ClockAt(Now));

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    [Theory]
    [InlineData(0, 1000)]
    [InlineData(-1, 1000)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public void IssueFrom_ApprovedWithInvalidEntitlement_ThrowsArgumentOutOfRange(int maxCards, int limit)
    {
        // Arrange
        var proposal = Approved(maxCards: maxCards, limit: limit);

        // Act
        var act = () => CustomerCards.IssueFrom(proposal, Gen(), ClockAt(Now));

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(act);
    }
}
