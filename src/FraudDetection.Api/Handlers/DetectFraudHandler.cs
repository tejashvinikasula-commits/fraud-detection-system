namespace FraudDetection.Api.Handlers;

using FraudDetection.Api.Commands;
using FraudDetection.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

public class DetectFraudHandler : IRequestHandler<DetectFraudCommand, DetectFraudResult>
{
    private readonly IIngestionAgent _ingestionAgent;
    private readonly IAnomalyDetectionAgent _anomalyDetectionAgent;
    private readonly IRiskScoringAgent _riskScoringAgent;
    private readonly IDecisionAgent _decisionAgent;
    private readonly IActionExecutionAgent _actionExecutionAgent;
    private readonly ILogger<DetectFraudHandler> _logger;

    public DetectFraudHandler(
        IIngestionAgent ingestionAgent,
        IAnomalyDetectionAgent anomalyDetectionAgent,
        IRiskScoringAgent riskScoringAgent,
        IDecisionAgent decisionAgent,
        IActionExecutionAgent actionExecutionAgent,
        ILogger<DetectFraudHandler> logger)
    {
        _ingestionAgent = ingestionAgent;
        _anomalyDetectionAgent = anomalyDetectionAgent;
        _riskScoringAgent = riskScoringAgent;
        _decisionAgent = decisionAgent;
        _actionExecutionAgent = actionExecutionAgent;
        _logger = logger;
    }

    public async Task<DetectFraudResult> Handle(DetectFraudCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing fraud detection for transaction {TransactionId}", request.Transaction.Id);

        // Step 1: Normalize
        var normalized = await _ingestionAgent.ExecuteAsync(request.Transaction, cancellationToken);

        // Step 2: Detect anomalies
        var anomalyScore = await _anomalyDetectionAgent.ExecuteAsync(normalized, cancellationToken);

        // Step 3: Calculate risk score
        var riskScore = await _riskScoringAgent.ExecuteAsync((normalized, anomalyScore), cancellationToken);

        // Step 4: Make decision
        var decision = await _decisionAgent.ExecuteAsync((normalized, anomalyScore, riskScore), cancellationToken);

        // Step 5: Create fraud case if needed
        Domain.Entities.FraudCase? fraudCase = null;
        if (decision.Decision >= Domain.Enums.FraudDecision.Flag)
        {
            fraudCase = await _actionExecutionAgent.CreateFraudCaseAsync(
                decision, normalized, riskScore, normalized.CorrelationId, cancellationToken);
        }

        return new DetectFraudResult
        {
            TransactionId = request.Transaction.Id,
            AccountId = request.Transaction.AccountId,
            NormalizedTransaction = normalized,
            AnomalyScore = anomalyScore,
            RiskScore = riskScore,
            Decision = decision,
            FraudCase = fraudCase
        };
    }
}

public class SuspendAccountHandler : IRequestHandler<SuspendAccountCommand, SuspendAccountResult>
{
    private readonly IActionExecutionAgent _actionExecutionAgent;
    private readonly ILogger<SuspendAccountHandler> _logger;

    public SuspendAccountHandler(IActionExecutionAgent actionExecutionAgent, ILogger<SuspendAccountHandler> logger)
    {
        _actionExecutionAgent = actionExecutionAgent;
        _logger = logger;
    }

    public async Task<SuspendAccountResult> Handle(SuspendAccountCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Suspending account {AccountId}", request.AccountId);

        try
        {
            await _actionExecutionAgent.FreezeAccountAsync(
                request.AccountId, request.Reason, Guid.NewGuid().ToString(), cancellationToken);

            return new SuspendAccountResult
            {
                AccountId = request.AccountId,
                Success = true,
                Message = $"Account {request.AccountId} suspended successfully"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to suspend account {AccountId}", request.AccountId);
            return new SuspendAccountResult
            {
                AccountId = request.AccountId,
                Success = false,
                Message = $"Failed to suspend account: {ex.Message}"
            };
        }
    }
}

public class CloseAccountHandler : IRequestHandler<CloseAccountCommand, CloseAccountResult>
{
    private readonly IClosureAgent _closureAgent;
    private readonly ICosmosDbRepository<Domain.Entities.FraudCase> _fraudCaseRepo;
    private readonly ILogger<CloseAccountHandler> _logger;

    public CloseAccountHandler(
        IClosureAgent closureAgent,
        ICosmosDbRepository<Domain.Entities.FraudCase> fraudCaseRepo,
        ILogger<CloseAccountHandler> logger)
    {
        _closureAgent = closureAgent;
        _fraudCaseRepo = fraudCaseRepo;
        _logger = logger;
    }

    public async Task<CloseAccountResult> Handle(CloseAccountCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Closing account {AccountId} for case {CaseId}", request.AccountId, request.CaseId);

        try
        {
            await _closureAgent.CloseAccountAsync(
                request.AccountId, request.CaseId, request.Reason, Guid.NewGuid().ToString(), cancellationToken);

            var fraudCases = await _fraudCaseRepo.QueryAsync(
                "SELECT * FROM c WHERE c.Id = @caseId",
                new Dictionary<string, object> { { "caseId", request.CaseId.ToString() } },
                cancellationToken);
            var fraudCase = fraudCases.FirstOrDefault();

            byte[]? reportPdf = null;
            if (fraudCase != null)
            {
                reportPdf = await _closureAgent.GenerateFraudReportAsync(fraudCase, cancellationToken);
                await _closureAgent.ArchiveRecordsAsync(fraudCase, reportPdf, cancellationToken);
                await _closureAgent.PublishClosureSummaryAsync(fraudCase, cancellationToken);
            }

            return new CloseAccountResult
            {
                AccountId = request.AccountId,
                Success = true,
                Message = $"Account {request.AccountId} closed successfully",
                ReportPdf = reportPdf
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to close account {AccountId}", request.AccountId);
            return new CloseAccountResult
            {
                AccountId = request.AccountId,
                Success = false,
                Message = $"Failed to close account: {ex.Message}"
            };
        }
    }
}

public class SubmitReviewHandler : IRequestHandler<SubmitReviewCommand, SubmitReviewResult>
{
    private readonly IHumanInTheLoopAgent _hitlAgent;
    private readonly ILogger<SubmitReviewHandler> _logger;

    public SubmitReviewHandler(IHumanInTheLoopAgent hitlAgent, ILogger<SubmitReviewHandler> logger)
    {
        _hitlAgent = hitlAgent;
        _logger = logger;
    }

    public async Task<SubmitReviewResult> Handle(SubmitReviewCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Submitting review for task {TaskId} by analyst {AnalystId}", request.TaskId, request.AnalystId);

        try
        {
            await _hitlAgent.CompleteReviewAsync(
                request.TaskId, request.ApprovedDecision, request.AnalystNotes, request.AnalystId, cancellationToken);

            return new SubmitReviewResult
            {
                TaskId = request.TaskId,
                Success = true,
                Message = "Review submitted successfully"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to submit review for task {TaskId}", request.TaskId);
            return new SubmitReviewResult
            {
                TaskId = request.TaskId,
                Success = false,
                Message = $"Failed to submit review: {ex.Message}"
            };
        }
    }
}
