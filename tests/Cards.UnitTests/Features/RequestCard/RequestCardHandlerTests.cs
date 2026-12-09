using Cards.Api.Domain;
using Cards.Api.Features.GetCustomerCards;
using Cards.Api.Features.RequestCard;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Cards.UnitTests.Features.RequestCard;

public class RequestCardHandlerTests
{
    private const string HolderName = "Maria Silva Secreta";
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private sealed class CapturingLogger : ILogger<RequestCardHandler>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Lines.Add(formatter(state, exception));
            if (state is IEnumerable<KeyValuePair<string, object?>> kv)
                Lines.AddRange(kv.Select(p => $"{p.Key}={p.Value}"));
        }
    }

    private readonly ICustomerCardsRepository _repository = Substitute.For<ICustomerCardsRepository>();
    private readonly CapturingLogger _logger = new();
    private readonly RequestCardHandler _handler;

    public RequestCardHandlerTests() =>
        _handler = new RequestCardHandler(_repository, new CardNumberGenerator(new SeededDigitSource(9)), new FakeTimeProvider(Now), _logger);

    private static CustomerCards Stored(int maxCards) =>
        CustomerCards.IssueFrom(Guid.NewGuid(), Guid.NewGuid(), HolderName, maxCards, 5000m,
            new CardNumberGenerator(new SeededDigitSource(42)), new FakeTimeProvider(Now));

    private static int TryAddCalls(ICustomerCardsRepository repo) =>
        repo.ReceivedCalls().Count(c => c.GetMethodInfo().Name == nameof(ICustomerCardsRepository.TryAddCardAsync));

    [Fact]
    public async Task HandleAsync_NoDocument_ReturnsNotFoundWithoutAdding()
    {
        // Arrange
        var id = Guid.NewGuid();
        _repository.GetByCustomerIdAsync(id, Arg.Any<CancellationToken>()).Returns((CustomerCards?)null);

        // Act
        var result = await _handler.HandleAsync(id, CancellationToken.None);

        // Assert
        Assert.IsType<NotFound>(result);
        Assert.Equal(0, TryAddCalls(_repository));
    }

    [Fact]
    public async Task HandleAsync_AlreadyAtMaxCards_ReturnsConflictProblemWithoutAdding()
    {
        // Arrange
        var stored = Stored(maxCards: 1);
        _repository.GetByCustomerIdAsync(stored.CustomerId, Arg.Any<CancellationToken>()).Returns(stored);

        // Act
        var result = await _handler.HandleAsync(stored.CustomerId, CancellationToken.None);

        // Assert
        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(409, problem.StatusCode);
        Assert.Equal(0, TryAddCalls(_repository));
    }

    [Fact]
    public async Task HandleAsync_RoomForAnotherCard_AddsNewActiveCardAndReturnsCreated()
    {
        // Arrange
        var stored = Stored(maxCards: 2);
        _repository.GetByCustomerIdAsync(stored.CustomerId, Arg.Any<CancellationToken>()).Returns(stored);
        Card? added = null;
        _repository.TryAddCardAsync(stored.CustomerId, Arg.Do<Card>(c => added = c), Arg.Any<CancellationToken>()).Returns(true);
        var expectedLast4 = new CardNumberGenerator(new SeededDigitSource(9)).Generate().Last4;

        // Act
        var result = await _handler.HandleAsync(stored.CustomerId, CancellationToken.None);

        // Assert
        Assert.NotNull(added);
        Assert.Equal(expectedLast4, added.Last4);
        Assert.Equal(HolderName, added.HolderName);
        Assert.Equal("12/31", added.Expiry);
        Assert.Equal(5000m, added.Limit);
        Assert.Equal(CardStatus.Active, added.Status);
        var created = Assert.IsType<Created<CardResponse>>(result);
        Assert.Equal($"**** **** **** {expectedLast4}", created.Value!.MaskedNumber);
        Assert.Equal("12/31", created.Value.Expiry);
        Assert.Equal(5000m, created.Value.Limit);
        Assert.Equal("Active", created.Value.Status);
    }

    [Fact]
    public async Task HandleAsync_LostTheRace_ReturnsConflictProblem()
    {
        // Arrange
        var stored = Stored(maxCards: 2);
        _repository.GetByCustomerIdAsync(stored.CustomerId, Arg.Any<CancellationToken>()).Returns(stored);
        _repository.TryAddCardAsync(stored.CustomerId, Arg.Any<Card>(), Arg.Any<CancellationToken>()).Returns(false);

        // Act
        var result = await _handler.HandleAsync(stored.CustomerId, CancellationToken.None);

        // Assert
        Assert.Equal(409, Assert.IsType<ProblemHttpResult>(result).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HandleAsync_AnyOutcome_NeverLogsHolderNameOrFullNumber(bool added)
    {
        // Arrange
        var stored = Stored(maxCards: 2);
        _repository.GetByCustomerIdAsync(stored.CustomerId, Arg.Any<CancellationToken>()).Returns(stored);
        _repository.TryAddCardAsync(stored.CustomerId, Arg.Any<Card>(), Arg.Any<CancellationToken>()).Returns(added);

        // Act
        await _handler.HandleAsync(stored.CustomerId, CancellationToken.None);

        // Assert
        Assert.DoesNotContain(_logger.Lines, l => l.Contains("Maria", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(_logger.Lines, l => System.Text.RegularExpressions.Regex.IsMatch(l, @"\d{13,}"));
    }
}
