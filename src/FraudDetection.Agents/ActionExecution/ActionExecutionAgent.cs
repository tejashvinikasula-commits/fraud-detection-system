namespace FraudDetection.Agents.ActionExecution;

using FraudDetection.Agents.Common;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Interfaces;
using FraudDetection.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

public class ActionExecutionAgent : AgentBase, IActionExecutionAgent
{
    private readonly ICosmosDbRepository<AccountProfile> _accountProfileRepo;
    private readonly ICosmosDbRepository<FraudCase> _fraudCaseRepo;
    private readonly INotificationService _notificationService;
    private readonly IBlobStorageService _blobStorageService;

    public override string AgentName => "ActionExecutionAgent";

    public ActionExecutionAgent(
        ILogger<ActionExecutionAgent> logger,
        IAuditRepository auditRepository,
        ICosmosDbRepository<AccountProfile> accountProfileRepo,
        ICosmosDbRepository<FraudCase> fraudCaseRepo,
        INotificationService notificationService,
        IBlobStorageService blobStorageService)
        : base(logger, auditRepository)
    {
        _accountProfileRepo = accountProfileRepo;
        _fraudCaseRepo = fraudCaseRepo;
        _notificationService = notificationService;
        _blobStorageService = blobStorageService;
    }

    public async Task FreezeAccountAsync(string accountId, string reason, string correlationId, CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Freezing account {AccountId}. Reason: {Reason}", AgentName, accountId, reason);

        var profile = await _accountProfileRepo.GetByIdAsync(accountId, accountId, cancellationToken);
        if (profile == null)
        {
            Logger.LogWarning("[{Agent}] Account {AccountId} not found for freeze operation", AgentName, accountId);
            return;
        }

        var previousStatus = profile.Status;
        profile.Status = AccountStatus.Suspended;
        profile.LastActivityAt = DateTime.UtcNow;
        await _accountProfileRepo.UpsertAsync(profile, profile.PartitionKey, cancellationToken);

        await WriteAuditAsync(
            caseId: string.Empty,
            accountId: accountId,
            action: "AccountFrozen",
            details: $"Account frozen. Reason: {reason}",
            previousState: previousStatus.ToString(),
            newState: AccountStatus.Suspended.ToString(),
            correlationId: correlationId,
            cancellationToken);
    }

    public async Task TriggerKycReVerificationAsync(string accountId, string correlationId, CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Triggering KYC re-verification for account {AccountId}", AgentName, accountId);

        var profile = await _accountProfileRepo.GetByIdAsync(accountId, accountId, cancellationToken);
        if (profile != null)
        {
            profile.Status = AccountStatus.KycReVerification;
            await _accountProfileRepo.UpsertAsync(profile, profile.PartitionKey, cancellationToken);
        }

        await WriteAuditAsync(
            caseId: string.Empty,
            accountId: accountId,
            action: "KycReVerificationTriggered",
            details: "KYC re-verification process initiated",
            previousState: null,
            newState: AccountStatus.KycReVerification.ToString(),
            correlationId: correlationId,
            cancellationToken);
    }

    public async Task NotifyCustomerAsync(string accountId, string subject, string message, CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Notifying customer for account {AccountId}. Subject: {Subject}", AgentName, accountId, subject);

        var profile = await _accountProfileRepo.GetByIdAsync(accountId, accountId, cancellationToken);
        if (profile == null)
        {
            Logger.LogWarning("[{Agent}] Account {AccountId} not found for notification", AgentName, accountId);
            return;
        }

        if (!string.IsNullOrEmpty(profile.Email))
        {
            var htmlContent = $@"
                <html><body>
                <h2>{subject}</h2>
                <p>Dear {profile.CustomerName},</p>
                <p>{message}</p>
                <p>If you believe this is an error, please contact our support team immediately.</p>
                <p>Reference: Account {accountId}</p>
                <p>Best regards,<br/>Fraud Detection Team</p>
                </body></html>";

            try
            {
                await _notificationService.SendEmailAsync(profile.Email, subject, htmlContent, cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[{Agent}] Failed to send email to {Email}", AgentName, profile.Email);
            }
        }

        if (!string.IsNullOrEmpty(profile.PhoneNumber))
        {
            try
            {
                var smsMessage = $"[Fraud Alert] {subject}: {message}. Contact support if unauthorized. Ref: {accountId}";
                await _notificationService.SendSmsAsync(profile.PhoneNumber, smsMessage, cancellationToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[{Agent}] Failed to send SMS to {Phone}", AgentName, profile.PhoneNumber);
            }
        }
    }

    public async Task WriteAuditLogAsync(AuditEntry auditEntry, CancellationToken cancellationToken = default)
    {
        await AuditRepository.AddAsync(auditEntry, cancellationToken);
    }

    public async Task<FraudCase> CreateFraudCaseAsync(
        DecisionResult decision, NormalizedTransaction transaction,
        CompositeRiskScore riskScore, string correlationId,
        CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Creating fraud case for account {AccountId}", AgentName, decision.AccountId);

        var fraudCase = new FraudCase
        {
            AccountId = decision.AccountId,
            CaseNumber = $"FC-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString()[..8].ToUpperInvariant()}",
            Decision = decision.Decision,
            RiskLevel = riskScore.RiskLevel,
            RiskScore = riskScore.FinalScore,
            DecisionReasoning = decision.Reasoning,
            RelatedTransactionIds = new List<Guid> { transaction.TransactionId },
            ReviewStatus = decision.RequiresHumanReview ? ReviewStatus.Pending : ReviewStatus.Approved,
            CreatedAt = DateTime.UtcNow,
            AuditTrail = new List<AuditEntry>
            {
                new()
                {
                    AccountId = decision.AccountId,
                    AgentName = AgentName,
                    Action = "FraudCaseCreated",
                    Details = $"Case created with decision: {decision.Decision}, Risk: {riskScore.RiskLevel}",
                    CorrelationId = correlationId
                }
            }
        };

        await _fraudCaseRepo.UpsertAsync(fraudCase, fraudCase.AccountId, cancellationToken);

        // Update account profile flag count
        var profile = await _accountProfileRepo.GetByIdAsync(decision.AccountId, decision.AccountId, cancellationToken);
        if (profile != null)
        {
            profile.FlagCount++;
            profile.LastFlaggedAt = DateTime.UtcNow;
            profile.CurrentRiskLevel = riskScore.RiskLevel;
            profile.CompositeRiskScore = riskScore.FinalScore;
            await _accountProfileRepo.UpsertAsync(profile, profile.PartitionKey, cancellationToken);
        }

        await WriteAuditAsync(
            caseId: fraudCase.Id.ToString(),
            accountId: decision.AccountId,
            action: "FraudCaseCreated",
            details: $"Case {fraudCase.CaseNumber} created. Decision: {decision.Decision}, Risk: {riskScore.RiskLevel}",
            previousState: null,
            newState: "Created",
            correlationId: correlationId,
            cancellationToken);

        return fraudCase;
    }
}
