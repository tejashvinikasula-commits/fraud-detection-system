namespace FraudDetection.Api.Queries;

using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using MediatR;

public record GetAccountRiskQuery(string AccountId) : IRequest<AccountRiskResponse?>;

public record AccountRiskResponse
{
    public string AccountId { get; init; } = string.Empty;
    public AccountStatus Status { get; init; }
    public RiskLevel CurrentRiskLevel { get; init; }
    public double CompositeRiskScore { get; init; }
    public int FlagCount { get; init; }
    public DateTime? LastFlaggedAt { get; init; }
}

public record GetPendingReviewsQuery : IRequest<List<ReviewTask>>;

public record GetAuditTrailQuery(string AccountId) : IRequest<List<AuditEntry>>;

public record GetFraudCaseQuery(string CaseId) : IRequest<FraudCase?>;
