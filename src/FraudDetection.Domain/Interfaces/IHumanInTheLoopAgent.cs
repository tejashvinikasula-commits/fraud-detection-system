namespace FraudDetection.Domain.Interfaces;

using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.ValueObjects;

public interface IHumanInTheLoopAgent
{
    string AgentName { get; }
    Task<ReviewTask> CreateReviewTaskAsync(FraudCase fraudCase, DecisionResult decision, string orchestratorInstanceId, CancellationToken cancellationToken = default);
    Task<ReviewTask?> GetReviewTaskAsync(Guid taskId, CancellationToken cancellationToken = default);
    Task<ReviewTask> CompleteReviewAsync(Guid taskId, FraudDecision approvedDecision, string analystNotes, string analystId, CancellationToken cancellationToken = default);
    Task<List<ReviewTask>> GetPendingReviewsAsync(CancellationToken cancellationToken = default);
}
