namespace FraudDetection.Orchestration.Activities;

using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using FraudDetection.Orchestration.Functions;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

public class FraudActivities
{
    private readonly IIngestionAgent _ingestionAgent;
    private readonly IAnomalyDetectionAgent _anomalyDetectionAgent;
    private readonly IRiskScoringAgent _riskScoringAgent;
    private readonly IDecisionAgent _decisionAgent;
    private readonly IActionExecutionAgent _actionExecutionAgent;
    private readonly IHumanInTheLoopAgent _hitlAgent;
    private readonly IClosureAgent _closureAgent;
    private readonly ILogger<FraudActivities> _logger;

    public FraudActivities(
        IIngestionAgent ingestionAgent,
        IAnomalyDetectionAgent anomalyDetectionAgent,
        IRiskScoringAgent riskScoringAgent,
        IDecisionAgent decisionAgent,
        IActionExecutionAgent actionExecutionAgent,
        IHumanInTheLoopAgent hitlAgent,
        IClosureAgent closureAgent,
        ILogger<FraudActivities> logger)
    {
        _ingestionAgent = ingestionAgent;
        _anomalyDetectionAgent = anomalyDetectionAgent;
        _riskScoringAgent = riskScoringAgent;
        _decisionAgent = decisionAgent;
        _actionExecutionAgent = actionExecutionAgent;
        _hitlAgent = hitlAgent;
        _closureAgent = closureAgent;
        _logger = logger;
    }

    [Function(nameof(NormalizeTransactionActivity))]
    public async Task<NormalizedTransaction> NormalizeTransactionActivity(
        [ActivityTrigger] Transaction transaction, FunctionContext context)
    {
        _logger.LogInformation("Activity: Normalizing transaction {TransactionId}", transaction.Id);
        return await _ingestionAgent.ExecuteAsync(transaction);
    }

    [Function(nameof(DetectAnomalyActivity))]
    public async Task<AnomalyScore> DetectAnomalyActivity(
        [ActivityTrigger] NormalizedTransaction transaction, FunctionContext context)
    {
        _logger.LogInformation("Activity: Detecting anomaly for transaction {TransactionId}", transaction.TransactionId);
        return await _anomalyDetectionAgent.ExecuteAsync(transaction);
    }

    [Function(nameof(CalculateRiskScoreActivity))]
    public async Task<CompositeRiskScore> CalculateRiskScoreActivity(
        [ActivityTrigger] RiskScoringInput input, FunctionContext context)
    {
        _logger.LogInformation("Activity: Calculating risk score for transaction {TransactionId}", input.Transaction.TransactionId);
        return await _riskScoringAgent.ExecuteAsync((input.Transaction, input.AnomalyScore));
    }

    [Function(nameof(MakeDecisionActivity))]
    public async Task<DecisionResult> MakeDecisionActivity(
        [ActivityTrigger] DecisionInput input, FunctionContext context)
    {
        _logger.LogInformation("Activity: Making decision for transaction {TransactionId}", input.Transaction.TransactionId);
        return await _decisionAgent.ExecuteAsync((input.Transaction, input.AnomalyScore, input.RiskScore));
    }

    [Function(nameof(ExecuteActionsActivity))]
    public async Task<FraudCase> ExecuteActionsActivity(
        [ActivityTrigger] ActionInput input, FunctionContext context)
    {
        _logger.LogInformation("Activity: Executing actions for decision {Decision} on account {AccountId}",
            input.Decision.Decision, input.Decision.AccountId);

        // Execute appropriate actions based on decision
        if (input.Decision.Decision >= FraudDecision.Suspend)
        {
            await _actionExecutionAgent.FreezeAccountAsync(
                input.Decision.AccountId,
                $"Fraud detected: {input.Decision.Reasoning}",
                input.CorrelationId);
        }

        if (input.Decision.Decision >= FraudDecision.Flag)
        {
            await _actionExecutionAgent.NotifyCustomerAsync(
                input.Decision.AccountId,
                "Security Alert: Suspicious Activity Detected",
                $"We have detected unusual activity on your account. Decision: {input.Decision.Decision}. " +
                "If you did not authorize this activity, please contact us immediately.");
        }

        if (input.Decision.Decision >= FraudDecision.Suspend)
        {
            await _actionExecutionAgent.TriggerKycReVerificationAsync(
                input.Decision.AccountId, input.CorrelationId);
        }

        var fraudCase = await _actionExecutionAgent.CreateFraudCaseAsync(
            input.Decision, input.Transaction, input.RiskScore, input.CorrelationId);

        return fraudCase;
    }

    [Function(nameof(CreateReviewTaskActivity))]
    public async Task<ReviewTask> CreateReviewTaskActivity(
        [ActivityTrigger] HitlInput input, FunctionContext context)
    {
        _logger.LogInformation("Activity: Creating review task for case {CaseNumber}", input.FraudCase.CaseNumber);
        return await _hitlAgent.CreateReviewTaskAsync(input.FraudCase, input.Decision, input.OrchestratorInstanceId);
    }

    [Function(nameof(CloseAccountActivity))]
    public async Task CloseAccountActivity(
        [ActivityTrigger] ClosureInput input, FunctionContext context)
    {
        _logger.LogInformation("Activity: Closing account {AccountId}", input.AccountId);
        await _closureAgent.CloseAccountAsync(input.AccountId, input.CaseId, input.Reason, input.CorrelationId);
    }

    [Function(nameof(GenerateReportActivity))]
    public async Task<byte[]> GenerateReportActivity(
        [ActivityTrigger] FraudCase fraudCase, FunctionContext context)
    {
        _logger.LogInformation("Activity: Generating report for case {CaseNumber}", fraudCase.CaseNumber);
        return await _closureAgent.GenerateFraudReportAsync(fraudCase);
    }

    [Function(nameof(ArchiveRecordsActivity))]
    public async Task ArchiveRecordsActivity(
        [ActivityTrigger] ArchiveInput input, FunctionContext context)
    {
        _logger.LogInformation("Activity: Archiving records for case {CaseNumber}", input.FraudCase.CaseNumber);
        await _closureAgent.ArchiveRecordsAsync(input.FraudCase, input.ReportPdf);
    }

    [Function(nameof(PublishClosureSummaryActivity))]
    public async Task PublishClosureSummaryActivity(
        [ActivityTrigger] FraudCase fraudCase, FunctionContext context)
    {
        _logger.LogInformation("Activity: Publishing closure summary for case {CaseNumber}", fraudCase.CaseNumber);
        await _closureAgent.PublishClosureSummaryAsync(fraudCase);
    }
}
