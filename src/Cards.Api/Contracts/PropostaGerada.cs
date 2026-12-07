// The namespace must be identical in every repo: MassTransit routes by full type name.
namespace Lastro.Contracts;

public enum ProposalStatus { Approved = 0, Denied = 1 }

public record PropostaGerada(
    Guid ProposalId, Guid CustomerId, string CustomerName, int Score, ProposalStatus Status,
    int MaxCards, decimal LimitPerCard, DateTimeOffset OccurredAt);
