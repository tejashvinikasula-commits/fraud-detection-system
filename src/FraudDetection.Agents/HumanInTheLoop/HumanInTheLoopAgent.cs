namespace FraudDetection.Agents.HumanInTheLoop;

using FraudDetection.Agents.Common;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

public class HumanInTheLoopAgent : AgentBase, IHumanInTheLoopAgent
{
    private readonly ICosmosDbRepository<ReviewTask> _reviewTaskRepo;
    private readonly ICosmosDbRepository<FraudCase> _fraudCaseRepo;

    public override string AgentName => "HumanInTheLoopAgent";

    public HumanInTheLoopAgent(
        ILogger<HumanInTheLoopAgent> logger,
        IAuditRepository auditRepository,
        ICosmosDbRepository<ReviewTask> reviewTaskRepo,
        ICosmosDbRepository<FraudCase> fraudCaseRepo)
        : base(logger, auditRepository)
    {
        _reviewTaskRepo = reviewTaskRepo;
        _fraudCaseRepo = fraudCaseRepo;
    }

    public async Task<ReviewTask> CreateReviewTaskAsync(
        FraudCase fraudCase, DecisionResult decision, string orchestratorInstanceId,
        CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Creating review task for case {CaseNumber}, account {AccountId}",
            AgentName, fraudCase.CaseNumber, fraudCase.AccountId);

        var reviewTask = new ReviewTask
        {
            CaseId = fraudCase.Id,
            AccountId = fraudCase.AccountId,
            Title = $"Fraud Review: {fraudCase.CaseNumber} - {decision.Decision}",
            Description = $"Risk Score: {fraudCase.RiskScore:F4} | Risk Level: {fraudCase.RiskLevel}\n" +
                          $"Decision: {decision.Decision} (Confidence: {decision.Confidence:P2})\n" +
                          $"Reasoning: {decision.Reasoning}\n\n" +
                          $"Chain of Thought:\n{decision.ChainOfThought}",
            Status = ReviewStatus.Pending,
            Priority = fraudCase.RiskLevel,
            OrchestratorInstanceId = orchestratorInstanceId,
            CreatedAt = DateTime.UtcNow
        };

        await _reviewTaskRepo.UpsertAsync(reviewTask, reviewTask.AccountId, cancellationToken);

        // Update fraud case status
        fraudCase.ReviewStatus = ReviewStatus.Pending;
        await _fraudCaseRepo.UpsertAsync(fraudCase, fraudCase.AccountId, cancellationToken);

        await WriteAuditAsync(
            caseId: fraudCase.Id.ToString(),
            accountId: fraudCase.AccountId,
            action: "ReviewTaskCreated",
            details: $"Review task {reviewTask.Id} created for case {fraudCase.CaseNumber}. Priority: {reviewTask.Priority}",
            previousState: null,
            newState: ReviewStatus.Pending.ToString(),
            correlationId: orchestratorInstanceId,
            cancellationToken);

        return reviewTask;
    }

    public async Task<ReviewTask?> GetReviewTaskAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        var tasks = await _reviewTaskRepo.QueryAsync(
            "SELECT * FROM c WHERE c.Id = @taskId",
            new Dictionary<string, object> { { "taskId", taskId.ToString() } },
            cancellationToken);
        return tasks.FirstOrDefault();
    }

    public async Task<ReviewTask> CompleteReviewAsync(
        Guid taskId, FraudDecision approvedDecision, string analystNotes, string analystId,
        CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Completing review task {TaskId} by analyst {AnalystId}",
            AgentName, taskId, analystId);

        var task = await GetReviewTaskAsync(taskId, cancellationToken)
            ?? throw new InvalidOperationException($"Review task {taskId} not found");

        task.Status = ReviewStatus.Approved;
        task.ApprovedDecision = approvedDecision;
        task.AnalystNotes = analystNotes;
        task.AssignedTo = analystId;
        task.AssignedAt ??= DateTime.UtcNow;
        task.CompletedAt = DateTime.UtcNow;

        await _reviewTaskRepo.UpsertAsync(task, task.AccountId, cancellationToken);

        // Update fraud case
        var fraudCases = await _fraudCaseRepo.QueryAsync(
            "SELECT * FROM c WHERE c.Id = @caseId",
            new Dictionary<string, object> { { "caseId", task.CaseId.ToString() } },
            cancellationToken);
        var fraudCase = fraudCases.FirstOrDefault();
        if (fraudCase != null)
        {
            fraudCase.ReviewStatus = ReviewStatus.Approved;
            fraudCase.AssignedAnalystId = analystId;
            fraudCase.AnalystNotes = analystNotes;
            fraudCase.Decision = approvedDecision;
            fraudCase.ResolvedAt = DateTime.UtcNow;
            await _fraudCaseRepo.UpsertAsync(fraudCase, fraudCase.AccountId, cancellationToken);
        }

        await WriteAuditAsync(
            caseId: task.CaseId.ToString(),
            accountId: task.AccountId,
            action: "ReviewCompleted",
            details: $"Review completed by {analystId}. Decision: {approvedDecision}. Notes: {analystNotes}",
            previousState: ReviewStatus.Pending.ToString(),
            newState: ReviewStatus.Approved.ToString(),
            correlationId: task.OrchestratorInstanceId,
            cancellationToken);

        return task;
    }

    public async Task<List<ReviewTask>> GetPendingReviewsAsync(CancellationToken cancellationToken = default)
    {
        var results = await _reviewTaskRepo.QueryAsync(
            "SELECT * FROM c WHERE c.Status = 0 ORDER BY c.CreatedAt ASC",
            cancellationToken: cancellationToken);
        return results.ToList();
    }
}
