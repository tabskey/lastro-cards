using System.Text.Json;
using System.Text.RegularExpressions;

using Cards.Api.Domain;
using Cards.Api.Features.GetCustomerCards;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Cards.UnitTests.Features.GetCustomerCards;

public class GetCustomerCardsHandlerTests
{
    private const string HolderName = "Maria Silva";

    private readonly ICustomerCardsRepository _repository = Substitute.For<ICustomerCardsRepository>();
    private readonly GetCustomerCardsHandler _handler;

    public GetCustomerCardsHandlerTests() => _handler = new GetCustomerCardsHandler(_repository);

    private static CustomerCards NewCards() =>
        CustomerCards.IssueFrom(Guid.NewGuid(), Guid.NewGuid(), HolderName, 2, 5000m,
            new CardNumberGenerator(new SeededDigitSource(42)),
            new FakeTimeProvider(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero)));

    [Fact]
    public async Task HandleAsync_CardsExist_ReturnsOkWithMaskedCards()
    {
        // Arrange
        var cards = NewCards();
        _repository.GetByCustomerIdAsync(cards.CustomerId, Arg.Any<CancellationToken>()).Returns(cards);

        // Act
        var result = await _handler.HandleAsync(cards.CustomerId, CancellationToken.None);

        // Assert
        var body = Assert.IsType<Ok<CustomerCardsResponse>>(result).Value!;
        Assert.Equal(cards.CustomerId, body.CustomerId);
        Assert.Equal(2, body.MaxCards);
        Assert.Equal(5000m, body.LimitPerCard);
        Assert.Single(body.Cards);
        for (var i = 0; i < 1; i++)
        {
            Assert.Equal($"**** **** **** {cards.Cards[i].Last4}", body.Cards[i].MaskedNumber);
            Assert.Equal(cards.Cards[i].Expiry, body.Cards[i].Expiry);
            Assert.Equal(5000m, body.Cards[i].Limit);
            Assert.Equal("Active", body.Cards[i].Status);
        }
    }

    [Fact]
    public async Task HandleAsync_NoCards_ReturnsNotFound()
    {
        // Arrange
        var id = Guid.NewGuid();
        _repository.GetByCustomerIdAsync(id, Arg.Any<CancellationToken>()).Returns((CustomerCards?)null);

        // Act
        var result = await _handler.HandleAsync(id, CancellationToken.None);

        // Assert
        Assert.IsType<NotFound>(result);
    }

    [Fact]
    public async Task HandleAsync_CardsExist_ResponseLeaksNeitherHolderNameNorFullNumber()
    {
        // Arrange
        var cards = NewCards();
        _repository.GetByCustomerIdAsync(cards.CustomerId, Arg.Any<CancellationToken>()).Returns(cards);

        // Act
        var result = await _handler.HandleAsync(cards.CustomerId, CancellationToken.None);

        // Assert
        var json = JsonSerializer.Serialize(Assert.IsType<Ok<CustomerCardsResponse>>(result).Value);
        Assert.DoesNotContain(HolderName, json);
        Assert.DoesNotMatch(new Regex(@"\d{13,}"), json);
    }

    [Fact]
    public async Task HandleAsync_OneOfTwoCardsIssued_RemainingCardsIsOne()
    {
        // Arrange
        var cards = NewCards();
        _repository.GetByCustomerIdAsync(cards.CustomerId, Arg.Any<CancellationToken>()).Returns(cards);

        // Act
        var result = await _handler.HandleAsync(cards.CustomerId, CancellationToken.None);

        // Assert
        Assert.Equal(1, Assert.IsType<Ok<CustomerCardsResponse>>(result).Value!.RemainingCards);
    }

    [Fact]
    public async Task HandleAsync_AllCardsIssued_RemainingCardsIsZero()
    {
        // Arrange
        var cards = CustomerCards.IssueFrom(Guid.NewGuid(), Guid.NewGuid(), HolderName, 1, 1000m,
            new CardNumberGenerator(new SeededDigitSource(42)),
            new FakeTimeProvider(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero)));
        _repository.GetByCustomerIdAsync(cards.CustomerId, Arg.Any<CancellationToken>()).Returns(cards);

        // Act
        var result = await _handler.HandleAsync(cards.CustomerId, CancellationToken.None);

        // Assert
        Assert.Equal(0, Assert.IsType<Ok<CustomerCardsResponse>>(result).Value!.RemainingCards);
    }
}
