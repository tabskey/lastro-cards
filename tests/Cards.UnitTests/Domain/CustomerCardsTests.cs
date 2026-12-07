using Cards.Api.Domain;

using Microsoft.Extensions.Time.Testing;

namespace Cards.UnitTests.Domain;

public class CustomerCardsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid ProposalId = Guid.NewGuid();

    private static CustomerCards Issue(int maxCards = 2, decimal limit = 5000m, string name = "Maria Silva",
        int seed = 42, DateTimeOffset? at = null) =>
        CustomerCards.IssueFrom(CustomerId, ProposalId, name, maxCards, limit, Gen(seed), ClockAt(at ?? Now));

    private static CardNumberGenerator Gen(int seed = 42) => new(new SeededDigitSource(seed));

    private static FakeTimeProvider ClockAt(DateTimeOffset at) => new(at);

    [Theory]
    [InlineData(1, 1000)]
    [InlineData(2, 5000)]
    public void IssueFrom_ApprovedBand_IssuesAllCardsWithEntitlement(int maxCards, int limit)
    {
        // Arrange

        // Act
        var sut = Issue(maxCards, limit);

        // Assert
        Assert.Equal(CustomerId, sut.CustomerId);
        Assert.Equal(ProposalId, sut.ProposalId);
        Assert.Equal(maxCards, sut.MaxCards);
        Assert.Equal(limit, sut.LimitPerCard);
        Assert.Equal(maxCards, sut.Cards.Count);
        Assert.All(sut.Cards, c => Assert.Equal(limit, c.Limit));
    }

    [Fact]
    public void IssueFrom_Approved_SetsHolderNameAndActiveStatus()
    {
        // Arrange

        // Act
        var sut = Issue(name: "Maria Silva");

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
        var at = new DateTimeOffset(y, m, d, 0, 0, 0, TimeSpan.Zero);

        // Act
        var sut = Issue(at: at);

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
        var sut = Issue(maxCards: 2, seed: 7);

        // Assert
        Assert.All(sut.Cards, c =>
        {
            Assert.Equal(4, c.Last4.Length);
            Assert.All(c.Last4, ch => Assert.True(char.IsAsciiDigit(ch)));
        });
        Assert.Equal(expected, sut.Cards.Select(c => c.Last4));
    }

    [Theory]
    [InlineData(0, 1000)]
    [InlineData(-1, 1000)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public void IssueFrom_ApprovedWithInvalidEntitlement_ThrowsArgumentOutOfRange(int maxCards, int limit)
    {
        // Arrange

        // Act
        var act = () => Issue(maxCards, limit);

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(act);
    }

    public enum Existing { None, SameCustomerAndProposal, SameCustomerOtherProposal, OtherCustomerSameProposal }

    [Theory]
    [InlineData(Existing.None, IssuanceDecision.Issue)]
    [InlineData(Existing.SameCustomerAndProposal, IssuanceDecision.Duplicate)]
    [InlineData(Existing.SameCustomerOtherProposal, IssuanceDecision.Conflict)]
    [InlineData(Existing.OtherCustomerSameProposal, IssuanceDecision.Conflict)]
    public void Decide_ExistingDocument_ReturnsExpectedDecision(Existing kind, IssuanceDecision expected)
    {
        // Arrange
        CustomerCards? existing = kind switch
        {
            Existing.None => null,
            Existing.SameCustomerAndProposal => CustomerCards.IssueFrom(CustomerId, ProposalId, "Maria", 1, 1000m, Gen(), ClockAt(Now)),
            Existing.SameCustomerOtherProposal => CustomerCards.IssueFrom(CustomerId, Guid.NewGuid(), "Maria", 1, 1000m, Gen(), ClockAt(Now)),
            _ => CustomerCards.IssueFrom(Guid.NewGuid(), ProposalId, "Maria", 1, 1000m, Gen(), ClockAt(Now)),
        };

        // Act
        var decision = CustomerCards.Decide(CustomerId, ProposalId, existing);

        // Assert
        Assert.Equal(expected, decision);
    }
}
