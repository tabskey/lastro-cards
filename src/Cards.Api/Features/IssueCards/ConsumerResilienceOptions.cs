namespace Cards.Api.Features.IssueCards;

public sealed record ConsumerResilienceOptions
{
    public const string Section = "Resilience";

    public TimeSpan[] RetryIntervals { get; init; } = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)];
    public TimeSpan[] RedeliveryIntervals { get; init; } = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)];
    public int KillSwitchActivationThreshold { get; init; } = 10;
    public double KillSwitchTripThreshold { get; init; } = 0.15;
    public TimeSpan KillSwitchRestartTimeout { get; init; } = TimeSpan.FromMinutes(1);
}
