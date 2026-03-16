namespace FraudDetection.Api.Commands;

using FraudDetection.Domain.Entities;
using FraudDetection.Domain.ValueObjects;
using MediatR;

public record DetectFraudCommand(Transaction Transaction) : IRequest<DetectFraudResult>;

public record DetectFraudResult
{
    public Guid TransactionId { get; init; }
    public string AccountId { get; init; } = string.Empty;
    public NormalizedTransaction NormalizedTransaction { get; init; } = null!;
    public AnomalyScore AnomalyScore { get; init; } = null!;
    public CompositeRiskScore RiskScore { get; init; } = null!;
    public DecisionResult Decision { get; init; } = null!;
    public FraudCase? FraudCase { get; init; }
    public string? WorkflowInstanceId { get; init; }
}

public record SuspendAccountCommand(string AccountId, string Reason) : IRequest<SuspendAccountResult>;

public record SuspendAccountResult
{
    public string AccountId { get; init; } = string.Empty;
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
}

public record CloseAccountCommand(string AccountId, Guid CaseId, string Reason) : IRequest<CloseAccountResult>;

public record CloseAccountResult
{
    public string AccountId { get; init; } = string.Empty;
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public byte[]? ReportPdf { get; init; }
}

public record SubmitReviewCommand(Guid TaskId, Domain.Enums.FraudDecision ApprovedDecision, string AnalystNotes, string AnalystId) : IRequest<SubmitReviewResult>;

public record SubmitReviewResult
{
    public Guid TaskId { get; init; }
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
}
