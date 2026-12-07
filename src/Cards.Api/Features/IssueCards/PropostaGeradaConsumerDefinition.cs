using Cards.Api.Domain;

using MassTransit;

using Microsoft.Extensions.Options;

namespace Cards.Api.Features.IssueCards;

public sealed class PropostaGeradaConsumerDefinition(IOptions<ConsumerResilienceOptions> options)
    : ConsumerDefinition<PropostaGeradaConsumer>
{
    private readonly ConsumerResilienceOptions _options = options.Value;

    protected override void ConfigureConsumer(
        IReceiveEndpointConfigurator endpointConfigurator,
        IConsumerConfigurator<PropostaGeradaConsumer> consumerConfigurator,
        IRegistrationContext context)
    {
        // Invalid data never heals by retrying: it goes straight to the _error queue.
        if (_options.RedeliveryIntervals.Length > 0)
        {
            endpointConfigurator.UseDelayedRedelivery(r =>
            {
                r.Intervals(_options.RedeliveryIntervals);
                r.Ignore<InconsistentProposalException>();
                r.Ignore<ArgumentException>();
            });
        }

        if (_options.RetryIntervals.Length > 0)
        {
            endpointConfigurator.UseMessageRetry(r =>
            {
                r.Intervals(_options.RetryIntervals);
                r.Ignore<InconsistentProposalException>();
                r.Ignore<ArgumentException>();
            });
        }

        endpointConfigurator.UseKillSwitch(k => k
            .SetActivationThreshold(_options.KillSwitchActivationThreshold)
            .SetTripThreshold(_options.KillSwitchTripThreshold)
            .SetRestartTimeout(_options.KillSwitchRestartTimeout));
    }
}
