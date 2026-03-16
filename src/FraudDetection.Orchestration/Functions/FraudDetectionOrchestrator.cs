namespace FraudDetection.Orchestration.Functions;

using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Azure.Functions.Worker;
using Microsoft.DurableTask;
using Microsoft.DurableTask.Client;
using Microsoft.Extensions.Logging;

public class FraudDetectionOrchestrator
{
    private readonly ILogger<FraudDetectionOrchestrator> _logger;

    public FraudDetectionOrchestrator(ILogger<FraudDetectionOrchestrator> logger)
    {
        _logger = logger;
    }

    [Function(nameof(FraudWorkflowOrchestrator))]
    public async Task<FraudWorkflowResult> FraudWorkflowOrchestrator(
        [OrchestrationTrigger] TaskOrchestrationContext context)
    {
        var input = context.GetInput<FraudWorkflowInput>()
            ?? throw new InvalidOperationException("Workflow input is required");

        var logger = context.CreateReplaySafeLogger<FraudDetectionOrchestrator>();
        logger.LogInformation("Starting fraud detection workflow for transaction {TransactionId}", input.Transaction.Id);

        var result = new FraudWorkflowResult
        {
            TransactionId = input.Transaction.Id,
            AccountId = input.Transaction.AccountId,
            CorrelationId = context.InstanceId,
            StartedAt = context.CurrentUtcDateTime
        };

        try
        {
            // Step 1: Ingestion Agent - Normalize transaction
            var normalized = await context.CallActivityAsync<NormalizedTransaction>(
                nameof(Activities.FraudActivities.NormalizeTransactionActivity), input.Transaction);
            result.NormalizedTransaction = normalized;

            // Step 2: Anomaly Detection Agent - Score fraud probability
            var anomalyScore = await context.CallActivityAsync<AnomalyScore>(
                nameof(Activities.FraudActivities.DetectAnomalyActivity), normalized);
            result.AnomalyScore = anomalyScore;

            // Step 3: Risk Scoring Agent - Calculate composite risk
            var riskInput = new RiskScoringInput { Transaction = normalized, AnomalyScore = anomalyScore };
            var riskScore = await context.CallActivityAsync<CompositeRiskScore>(
                nameof(Activities.FraudActivities.CalculateRiskScoreActivity), riskInput);
            result.RiskScore = riskScore;

            // Step 4: Decision Agent - Determine action
            var decisionInput = new DecisionInput
            {
                Transaction = normalized,
                AnomalyScore = anomalyScore,
                RiskScore = riskScore
            };
            var decision = await context.CallActivityAsync<DecisionResult>(
                nameof(Activities.FraudActivities.MakeDecisionActivity), decisionInput);
            result.Decision = decision;

            // Step 5: Action Execution Agent - Execute decision
            var actionInput = new ActionInput
            {
                Decision = decision,
                Transaction = normalized,
                RiskScore = riskScore,
                CorrelationId = context.InstanceId
            };
            var fraudCase = await context.CallActivityAsync<FraudCase>(
                nameof(Activities.FraudActivities.ExecuteActionsActivity), actionInput);
            result.FraudCase = fraudCase;

            // Step 6: Human-in-the-Loop (if required)
            if (decision.RequiresHumanReview)
            {
                logger.LogInformation("Human review required for case {CaseNumber}", fraudCase.CaseNumber);

                var hitlInput = new HitlInput
                {
                    FraudCase = fraudCase,
                    Decision = decision,
                    OrchestratorInstanceId = context.InstanceId
                };

                var reviewTask = await context.CallActivityAsync<ReviewTask>(
                    nameof(Activities.FraudActivities.CreateReviewTaskActivity), hitlInput);
                result.ReviewTask = reviewTask;

                // Wait for external event (analyst approval) with timeout
                var approvalEvent = await context.WaitForExternalEvent<ReviewApprovalEvent>(
                    "ReviewCompleted", CancellationToken.None);

                if (approvalEvent != null)
                {
                    result.AnalystDecision = approvalEvent.ApprovedDecision;
                    decision = decision with { Decision = approvalEvent.ApprovedDecision };
                }
                else
                {
                    logger.LogWarning("Review timed out for case {CaseNumber}. Escalating.", fraudCase.CaseNumber);
                    result.ReviewTimedOut = true;
                }
            }

            // Step 7: Closure Agent (if decision is Close)
            if (decision.Decision == FraudDecision.Close)
            {
                var closureInput = new ClosureInput
                {
                    AccountId = normalized.AccountId,
                    CaseId = fraudCase.Id,
                    FraudCase = fraudCase,
                    Reason = decision.Reasoning,
                    CorrelationId = context.InstanceId
                };

                await context.CallActivityAsync(
                    nameof(Activities.FraudActivities.CloseAccountActivity), closureInput);

                var reportPdf = await context.CallActivityAsync<byte[]>(
                    nameof(Activities.FraudActivities.GenerateReportActivity), fraudCase);

                var archiveInput = new ArchiveInput { FraudCase = fraudCase, ReportPdf = reportPdf };
                await context.CallActivityAsync(
                    nameof(Activities.FraudActivities.ArchiveRecordsActivity), archiveInput);

                await context.CallActivityAsync(
                    nameof(Activities.FraudActivities.PublishClosureSummaryActivity), fraudCase);

                result.AccountClosed = true;
            }

            result.CompletedAt = context.CurrentUtcDateTime;
            result.Success = true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fraud workflow failed for transaction {TransactionId}", input.Transaction.Id);
            result.Error = ex.Message;
            result.Success = false;
            result.CompletedAt = context.CurrentUtcDateTime;
        }

        return result;
    }

    [Function(nameof(StartFraudWorkflow))]
    public async Task<string> StartFraudWorkflow(
        [ServiceBusTrigger("transaction-ingestion", Connection = "ServiceBusConnection")]
        Transaction transaction,
        [DurableClient] DurableTaskClient client,
        FunctionContext context)
    {
        var logger = context.GetLogger<FraudDetectionOrchestrator>();
        logger.LogInformation("Received transaction {TransactionId} from Service Bus", transaction.Id);

        var input = new FraudWorkflowInput { Transaction = transaction };
        var instanceId = await client.ScheduleNewOrchestrationInstanceAsync(
            nameof(FraudWorkflowOrchestrator), input);

        logger.LogInformation("Started fraud workflow {InstanceId} for transaction {TransactionId}",
            instanceId, transaction.Id);

        return instanceId;
    }

    [Function(nameof(SubmitReviewApproval))]
    public async Task SubmitReviewApproval(
        [DurableClient] DurableTaskClient client,
        string instanceId,
        ReviewApprovalEvent approvalEvent)
    {
        await client.RaiseEventAsync(instanceId, "ReviewCompleted", approvalEvent);
        _logger.LogInformation("Review approval submitted for orchestrator {InstanceId}", instanceId);
    }
}

// Workflow DTOs
public class FraudWorkflowInput
{
    public Transaction Transaction { get; set; } = null!;
}

public class FraudWorkflowResult
{
    public Guid TransactionId { get; set; }
    public string AccountId { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public NormalizedTransaction? NormalizedTransaction { get; set; }
    public AnomalyScore? AnomalyScore { get; set; }
    public CompositeRiskScore? RiskScore { get; set; }
    public DecisionResult? Decision { get; set; }
    public FraudCase? FraudCase { get; set; }
    public ReviewTask? ReviewTask { get; set; }
    public FraudDecision? AnalystDecision { get; set; }
    public bool ReviewTimedOut { get; set; }
    public bool AccountClosed { get; set; }
    public bool Success { get; set; }
    public string? Error { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class ReviewApprovalEvent
{
    public Guid TaskId { get; set; }
    public FraudDecision ApprovedDecision { get; set; }
    public string AnalystId { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
}

public class RiskScoringInput
{
    public NormalizedTransaction Transaction { get; set; } = null!;
    public AnomalyScore AnomalyScore { get; set; } = null!;
}

public class DecisionInput
{
    public NormalizedTransaction Transaction { get; set; } = null!;
    public AnomalyScore AnomalyScore { get; set; } = null!;
    public CompositeRiskScore RiskScore { get; set; } = null!;
}

public class ActionInput
{
    public DecisionResult Decision { get; set; } = null!;
    public NormalizedTransaction Transaction { get; set; } = null!;
    public CompositeRiskScore RiskScore { get; set; } = null!;
    public string CorrelationId { get; set; } = string.Empty;
}

public class HitlInput
{
    public FraudCase FraudCase { get; set; } = null!;
    public DecisionResult Decision { get; set; } = null!;
    public string OrchestratorInstanceId { get; set; } = string.Empty;
}

public class ClosureInput
{
    public string AccountId { get; set; } = string.Empty;
    public Guid CaseId { get; set; }
    public FraudCase FraudCase { get; set; } = null!;
    public string Reason { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
}

public class ArchiveInput
{
    public FraudCase FraudCase { get; set; } = null!;
    public byte[] ReportPdf { get; set; } = Array.Empty<byte>();
}
