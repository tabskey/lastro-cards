using Cards.Api.Domain;
using Cards.Api.Features.IssueCards;

using Lastro.Contracts;

using MassTransit;
using MassTransit.Testing;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Cards.UnitTests.Features.IssueCards;

public class PropostaGeradaConsumerTests
{
    private const string Name = "Maria Silva Secreta";
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private sealed class CapturingLogger<T> : ILogger<T>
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

    private static PropostaGerada Proposal(ProposalStatus status, int score, int maxCards, decimal limit) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Name, score, status, maxCards, limit, Now);

    public enum Stored { None, Matching, Conflicting }

    private static ICustomerCardsRepository RepoWith(Stored stored, PropostaGerada m)
    {
        var repo = Substitute.For<ICustomerCardsRepository>();
        var gen = new CardNumberGenerator(new SeededDigitSource(7));
        var clock = new FakeTimeProvider(Now);
        CustomerCards? existing = stored switch
        {
            Stored.None => null,
            Stored.Matching => CustomerCards.IssueFrom(m.CustomerId, m.ProposalId, Name, 1, 1000m, gen, clock),
            _ => CustomerCards.IssueFrom(m.CustomerId, Guid.NewGuid(), Name, 1, 1000m, gen, clock),
        };
        repo.FindByCustomerOrProposalAsync(m.CustomerId, m.ProposalId, Arg.Any<CancellationToken>()).Returns(existing);
        return repo;
    }

    private static async Task<(ITestHarness Harness, ServiceProvider Provider)> StartAsync(
        ICustomerCardsRepository repo, CapturingLogger<PropostaGeradaConsumer> logger)
    {
        var provider = new ServiceCollection()
            .AddSingleton(repo)
            .AddSingleton(new CardNumberGenerator(new SeededDigitSource(1)))
            .AddSingleton<TimeProvider>(new FakeTimeProvider(Now))
            .AddSingleton<ILogger<PropostaGeradaConsumer>>(logger)
            .AddMassTransitTestHarness(x => x.AddConsumer<PropostaGeradaConsumer>())
            .BuildServiceProvider(true);
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        return (harness, provider);
    }

    [Theory]
    [InlineData(800, 2, 5000)]
    [InlineData(501, 2, 5000)]
    [InlineData(300, 1, 1000)]
    [InlineData(101, 1, 1000)]
    public async Task Consume_NothingStored_SavesEntitlementAndIssuesBandCards(int score, int maxCards, int limit)
    {
        // Arrange
        var message = Proposal(ProposalStatus.Approved, score, maxCards, limit);
        var repo = RepoWith(Stored.None, message);
        var (harness, provider) = await StartAsync(repo, new());
        await using var _ = provider;

        // Act
        await harness.Bus.Publish(message);

        // Assert
        Assert.True(await harness.Consumed.Any<PropostaGerada>());
        Assert.False(await harness.Published.Any<Fault<PropostaGerada>>());
        var saved = Assert.Single(repo.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ICustomerCardsRepository.AddAsync))
            .GetArguments()[0] as CustomerCards;
        Assert.NotNull(saved);
        Assert.Equal(message.CustomerId, saved.CustomerId);
        Assert.Equal(message.ProposalId, saved.ProposalId);
        Assert.Equal(maxCards, saved.MaxCards);
        Assert.Equal(limit, saved.LimitPerCard);
        Assert.Equal(maxCards, saved.Cards.Count);
        Assert.All(saved.Cards, c =>
        {
            Assert.Equal(limit, c.Limit);
            Assert.Equal(Name, c.HolderName);
        });
    }

    [Fact]
    public async Task Consume_Denied_SavesNothingAndAcks()
    {
        // Arrange
        var repo = Substitute.For<ICustomerCardsRepository>();
        var (harness, provider) = await StartAsync(repo, new());
        await using var _ = provider;

        // Act
        await harness.Bus.Publish(Proposal(ProposalStatus.Denied, 100, 0, 0));

        // Assert
        Assert.True(await harness.Consumed.Any<PropostaGerada>());
        Assert.False(await harness.Published.Any<Fault<PropostaGerada>>());
        await repo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Consume_DuplicateProposal_AcksWithoutSaving()
    {
        // Arrange
        var message = Proposal(ProposalStatus.Approved, 800, 2, 5000);
        var repo = RepoWith(Stored.Matching, message);
        var (harness, provider) = await StartAsync(repo, new());
        await using var _ = provider;

        // Act
        await harness.Bus.Publish(message);

        // Assert
        Assert.True(await harness.Consumed.Any<PropostaGerada>());
        Assert.False(await harness.Published.Any<Fault<PropostaGerada>>());
        await repo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Consume_Conflict_FaultsWithInconsistentProposalExceptionWithoutSaving()
    {
        // Arrange
        var message = Proposal(ProposalStatus.Approved, 800, 2, 5000);
        var repo = RepoWith(Stored.Conflicting, message);
        var (harness, provider) = await StartAsync(repo, new());
        await using var _ = provider;

        // Act
        await harness.Bus.Publish(message);

        // Assert
        var fault = Assert.Single(await harness.Published.SelectAsync<Fault<PropostaGerada>>().ToListAsync());
        Assert.Contains(nameof(InconsistentProposalException), fault.Context.Message.Exceptions[0].ExceptionType);
        Assert.DoesNotContain(Name, fault.Context.Message.Exceptions[0].Message, StringComparison.OrdinalIgnoreCase);
        await repo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Theory]
    [InlineData(ProposalStatus.Approved, Stored.None)]
    [InlineData(ProposalStatus.Approved, Stored.Matching)]
    [InlineData(ProposalStatus.Approved, Stored.Conflicting)]
    [InlineData(ProposalStatus.Denied, Stored.None)]
    public async Task Consume_AnyOutcome_NeverLogsCustomerName(ProposalStatus status, Stored stored)
    {
        // Arrange
        var message = status == ProposalStatus.Approved ? Proposal(status, 800, 2, 5000) : Proposal(status, 100, 0, 0);
        var repo = RepoWith(stored, message);
        var logger = new CapturingLogger<PropostaGeradaConsumer>();
        var (harness, provider) = await StartAsync(repo, logger);
        await using var _ = provider;

        // Act
        await harness.Bus.Publish(message);

        // Assert
        Assert.True(await harness.Consumed.Any<PropostaGerada>());
        Assert.NotEmpty(logger.Lines);
        Assert.DoesNotContain(logger.Lines, l => l.Contains(Name, StringComparison.OrdinalIgnoreCase));
    }

    private static readonly ConsumerResilienceOptions FastRetry = new()
    {
        RetryIntervals = [TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(10)],
        RedeliveryIntervals = [], // delayed redelivery needs the broker plugin; not exercised in unit tests
    };

    private static async Task<(ITestHarness Harness, ServiceProvider Provider)> StartResilientAsync(ICustomerCardsRepository repo)
    {
        var provider = new ServiceCollection()
            .AddSingleton(repo)
            .AddSingleton(new CardNumberGenerator(new SeededDigitSource(1)))
            .AddSingleton<TimeProvider>(new FakeTimeProvider(Now))
            .AddSingleton<ILogger<PropostaGeradaConsumer>>(new CapturingLogger<PropostaGeradaConsumer>())
            .AddSingleton(Microsoft.Extensions.Options.Options.Create(FastRetry))
            .AddMassTransitTestHarness(x => x.AddConsumer<PropostaGeradaConsumer, PropostaGeradaConsumerDefinition>())
            .BuildServiceProvider(true);
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        return (harness, provider);
    }

    private static int Calls(ICustomerCardsRepository repo, string method) =>
        repo.ReceivedCalls().Count(c => c.GetMethodInfo().Name == method);

    [Fact]
    public async Task Consume_TransientFailureThenSuccess_RetriesAndConsumesWithoutFault()
    {
        // Arrange
        var message = Proposal(ProposalStatus.Approved, 800, 2, 5000);
        var repo = Substitute.For<ICustomerCardsRepository>();
        repo.FindByCustomerOrProposalAsync(default, default, default).ReturnsForAnyArgs(
            _ => throw new TimeoutException(), _ => throw new TimeoutException(), _ => Task.FromResult<CustomerCards?>(null));
        var (harness, provider) = await StartResilientAsync(repo);
        await using var _ = provider;

        // Act
        await harness.Bus.Publish(message);

        // Assert
        Assert.True(await harness.Consumed.Any<PropostaGerada>(x => x.Context.Message.ProposalId == message.ProposalId));
        Assert.True(await harness.GetConsumerHarness<PropostaGeradaConsumer>().Consumed.Any<PropostaGerada>());
        Assert.False(await harness.Published.Any<Fault<PropostaGerada>>());
        Assert.Equal(3, Calls(repo, nameof(ICustomerCardsRepository.FindByCustomerOrProposalAsync)));
        Assert.Equal(1, Calls(repo, nameof(ICustomerCardsRepository.AddAsync)));
    }

    [Fact]
    public async Task Consume_PersistentFailure_RetriesThenPublishesFault()
    {
        // Arrange
        var message = Proposal(ProposalStatus.Approved, 800, 2, 5000);
        var repo = Substitute.For<ICustomerCardsRepository>();
        repo.FindByCustomerOrProposalAsync(default, default, default).ReturnsForAnyArgs<Task<CustomerCards?>>(_ => throw new TimeoutException());
        var (harness, provider) = await StartResilientAsync(repo);
        await using var _ = provider;

        // Act
        await harness.Bus.Publish(message);

        // Assert
        Assert.True(await harness.Published.Any<Fault<PropostaGerada>>());
        Assert.Equal(4, Calls(repo, nameof(ICustomerCardsRepository.FindByCustomerOrProposalAsync)));
        Assert.Equal(0, Calls(repo, nameof(ICustomerCardsRepository.AddAsync)));
    }

    [Fact]
    public async Task Consume_InconsistentProposal_FaultsWithoutRetry()
    {
        // Arrange
        var message = Proposal(ProposalStatus.Approved, 800, 2, 5000);
        var repo = RepoWith(Stored.Conflicting, message);
        var (harness, provider) = await StartResilientAsync(repo);
        await using var _ = provider;

        // Act
        await harness.Bus.Publish(message);

        // Assert
        Assert.True(await harness.Published.Any<Fault<PropostaGerada>>());
        Assert.Equal(1, Calls(repo, nameof(ICustomerCardsRepository.FindByCustomerOrProposalAsync)));
    }

    [Fact]
    public async Task Consume_ArgumentOutOfRange_FaultsWithoutRetry()
    {
        // Arrange
        var message = Proposal(ProposalStatus.Approved, 800, 0, 5000);
        var repo = RepoWith(Stored.None, message);
        var (harness, provider) = await StartResilientAsync(repo);
        await using var _ = provider;

        // Act
        await harness.Bus.Publish(message);

        // Assert
        Assert.True(await harness.Published.Any<Fault<PropostaGerada>>());
        Assert.Equal(1, Calls(repo, nameof(ICustomerCardsRepository.FindByCustomerOrProposalAsync)));
        Assert.Equal(0, Calls(repo, nameof(ICustomerCardsRepository.AddAsync)));
    }

    [Fact]
    public async Task Consume_InsertFailsButDocumentExistsOnRetry_TreatsAsDuplicate()
    {
        // Arrange
        // Covers a concurrent duplicate insert and an insert that persisted but whose acknowledgement was lost.
        var message = Proposal(ProposalStatus.Approved, 800, 2, 5000);
        var matching = CustomerCards.IssueFrom(
            message.CustomerId, message.ProposalId, Name, 1, 1000m, new CardNumberGenerator(new SeededDigitSource(7)), new FakeTimeProvider(Now));
        var repo = Substitute.For<ICustomerCardsRepository>();
        repo.FindByCustomerOrProposalAsync(default, default, default)
            .ReturnsForAnyArgs(Task.FromResult<CustomerCards?>(null), Task.FromResult<CustomerCards?>(matching));
        repo.AddAsync(default!, default).ReturnsForAnyArgs<Task>(_ => throw new InvalidOperationException("duplicate key"));
        var (harness, provider) = await StartResilientAsync(repo);
        await using var _ = provider;

        // Act
        await harness.Bus.Publish(message);

        // Assert
        Assert.True(await harness.GetConsumerHarness<PropostaGeradaConsumer>().Consumed.Any<PropostaGerada>());
        Assert.False(await harness.Published.Any<Fault<PropostaGerada>>());
        Assert.Equal(1, Calls(repo, nameof(ICustomerCardsRepository.AddAsync)));
        Assert.Equal(2, Calls(repo, nameof(ICustomerCardsRepository.FindByCustomerOrProposalAsync)));
    }

    [Fact]
    public void Options_Defaults_MatchArchitectureSection9()
    {
        // Arrange / Act
        var o = new ConsumerResilienceOptions();

        // Assert
        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)], o.RetryIntervals);
        Assert.Equal([TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)], o.RedeliveryIntervals);
        Assert.Equal(10, o.KillSwitchActivationThreshold);
        Assert.Equal(0.15, o.KillSwitchTripThreshold);
        Assert.Equal(TimeSpan.FromMinutes(1), o.KillSwitchRestartTimeout);
    }
}
