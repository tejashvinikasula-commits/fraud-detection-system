namespace FraudDetection.Agents.Closure;

using System.Text;
using FraudDetection.Agents.Common;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using FraudDetection.Domain.Events;
using FraudDetection.Domain.Interfaces;
using Microsoft.Extensions.Logging;

public class ClosureAgent : AgentBase, IClosureAgent
{
    private readonly ICosmosDbRepository<AccountProfile> _accountProfileRepo;
    private readonly ICosmosDbRepository<FraudCase> _fraudCaseRepo;
    private readonly IBlobStorageService _blobStorageService;
    private readonly IEventPublisher _eventPublisher;
    private readonly IOpenAIService _openAIService;

    public override string AgentName => "ClosureAgent";

    public ClosureAgent(
        ILogger<ClosureAgent> logger,
        IAuditRepository auditRepository,
        ICosmosDbRepository<AccountProfile> accountProfileRepo,
        ICosmosDbRepository<FraudCase> fraudCaseRepo,
        IBlobStorageService blobStorageService,
        IEventPublisher eventPublisher,
        IOpenAIService openAIService)
        : base(logger, auditRepository)
    {
        _accountProfileRepo = accountProfileRepo;
        _fraudCaseRepo = fraudCaseRepo;
        _blobStorageService = blobStorageService;
        _eventPublisher = eventPublisher;
        _openAIService = openAIService;
    }

    public async Task CloseAccountAsync(string accountId, Guid caseId, string reason, string correlationId, CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Closing account {AccountId} for case {CaseId}", AgentName, accountId, caseId);

        var profile = await _accountProfileRepo.GetByIdAsync(accountId, accountId, cancellationToken);
        if (profile == null)
        {
            Logger.LogWarning("[{Agent}] Account {AccountId} not found for closure", AgentName, accountId);
            return;
        }

        // Idempotency: skip if already closed
        if (profile.Status == AccountStatus.Closed)
        {
            Logger.LogInformation("[{Agent}] Account {AccountId} is already closed. Skipping.", AgentName, accountId);
            return;
        }

        var previousStatus = profile.Status;
        profile.Status = AccountStatus.Closed;
        profile.LastActivityAt = DateTime.UtcNow;
        await _accountProfileRepo.UpsertAsync(profile, profile.PartitionKey, cancellationToken);

        var fraudCases = await _fraudCaseRepo.QueryAsync(
            "SELECT * FROM c WHERE c.Id = @caseId",
            new Dictionary<string, object> { { "caseId", caseId.ToString() } },
            cancellationToken);
        var fraudCase = fraudCases.FirstOrDefault();
        if (fraudCase != null)
        {
            fraudCase.ClosedAt = DateTime.UtcNow;
            await _fraudCaseRepo.UpsertAsync(fraudCase, fraudCase.AccountId, cancellationToken);
        }

        await WriteAuditAsync(
            caseId: caseId.ToString(),
            accountId: accountId,
            action: "AccountClosed",
            details: $"Account closed. Reason: {reason}",
            previousState: previousStatus.ToString(),
            newState: AccountStatus.Closed.ToString(),
            correlationId: correlationId,
            cancellationToken);
    }

    public async Task<byte[]> GenerateFraudReportAsync(FraudCase fraudCase, CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Generating fraud report for case {CaseNumber}", AgentName, fraudCase.CaseNumber);

        string reportSummary;
        try
        {
            var userPrompt = string.Format(PromptTemplates.FraudReportUser,
                fraudCase.CaseNumber,
                fraudCase.AccountId,
                fraudCase.Decision,
                fraudCase.RiskLevel,
                fraudCase.RiskScore,
                fraudCase.DecisionReasoning,
                string.Join(", ", fraudCase.RelatedTransactionIds),
                fraudCase.CreatedAt,
                fraudCase.ResolvedAt?.ToString() ?? "Pending");

            reportSummary = await _openAIService.GetCompletionAsync(
                PromptTemplates.FraudReportSystem, userPrompt, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "[{Agent}] Failed to generate AI report summary, using basic template", AgentName);
            reportSummary = $"Fraud case {fraudCase.CaseNumber} for account {fraudCase.AccountId}. " +
                           $"Decision: {fraudCase.Decision}, Risk Level: {fraudCase.RiskLevel}, Score: {fraudCase.RiskScore:F4}";
        }

        var reportContent = GenerateReportContent(fraudCase, reportSummary);
        var pdfBytes = Encoding.UTF8.GetBytes(reportContent);

        Logger.LogInformation("[{Agent}] Fraud report generated for case {CaseNumber}, size: {Size} bytes",
            AgentName, fraudCase.CaseNumber, pdfBytes.Length);

        return pdfBytes;
    }

    public async Task ArchiveRecordsAsync(FraudCase fraudCase, byte[] reportPdf, CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Archiving records for case {CaseNumber}", AgentName, fraudCase.CaseNumber);

        var blobName = $"fraud-reports/{fraudCase.CaseNumber}/{DateTime.UtcNow:yyyyMMdd-HHmmss}-report.pdf";
        await _blobStorageService.UploadAsync("fraud-archive", blobName, reportPdf, "application/pdf", cancellationToken);

        var caseJson = System.Text.Json.JsonSerializer.Serialize(fraudCase);
        var caseJsonBytes = Encoding.UTF8.GetBytes(caseJson);
        var caseBlobName = $"fraud-reports/{fraudCase.CaseNumber}/{DateTime.UtcNow:yyyyMMdd-HHmmss}-case-data.json";
        await _blobStorageService.UploadAsync("fraud-archive", caseBlobName, caseJsonBytes, "application/json", cancellationToken);

        await WriteAuditAsync(
            caseId: fraudCase.Id.ToString(),
            accountId: fraudCase.AccountId,
            action: "RecordsArchived",
            details: $"Report and case data archived to blob storage. Report: {blobName}",
            previousState: null,
            newState: "Archived",
            correlationId: fraudCase.Id.ToString(),
            cancellationToken);
    }

    public async Task PublishClosureSummaryAsync(FraudCase fraudCase, CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("[{Agent}] Publishing closure summary for case {CaseNumber}", AgentName, fraudCase.CaseNumber);

        var closureEvent = new AccountClosedEvent
        {
            AccountId = fraudCase.AccountId,
            CaseId = fraudCase.Id,
            CaseNumber = fraudCase.CaseNumber,
            Reason = fraudCase.DecisionReasoning,
            CorrelationId = fraudCase.Id.ToString()
        };

        await _eventPublisher.PublishAsync(closureEvent, "account-closures", cancellationToken);

        await WriteAuditAsync(
            caseId: fraudCase.Id.ToString(),
            accountId: fraudCase.AccountId,
            action: "ClosureSummaryPublished",
            details: $"Closure summary published to Event Grid for Power BI. Case: {fraudCase.CaseNumber}",
            previousState: null,
            newState: "Published",
            correlationId: fraudCase.Id.ToString(),
            cancellationToken);
    }

    private static string GenerateReportContent(FraudCase fraudCase, string aiSummary)
    {
        var sb = new StringBuilder();
        sb.AppendLine("===========================================================");
        sb.AppendLine("                    FRAUD INVESTIGATION REPORT              ");
        sb.AppendLine("===========================================================");
        sb.AppendLine();
        sb.AppendLine($"  Case Number:     {fraudCase.CaseNumber}");
        sb.AppendLine($"  Account ID:      {fraudCase.AccountId}");
        sb.AppendLine($"  Date Created:    {fraudCase.CreatedAt:yyyy-MM-dd HH:mm:ss UTC}");
        sb.AppendLine($"  Date Resolved:   {fraudCase.ResolvedAt?.ToString("yyyy-MM-dd HH:mm:ss UTC") ?? "Pending"}");
        sb.AppendLine($"  Date Closed:     {fraudCase.ClosedAt?.ToString("yyyy-MM-dd HH:mm:ss UTC") ?? "N/A"}");
        sb.AppendLine();
        sb.AppendLine("-----------------------------------------------------------");
        sb.AppendLine("  RISK ASSESSMENT");
        sb.AppendLine("-----------------------------------------------------------");
        sb.AppendLine($"  Decision:        {fraudCase.Decision}");
        sb.AppendLine($"  Risk Level:      {fraudCase.RiskLevel}");
        sb.AppendLine($"  Risk Score:      {fraudCase.RiskScore:F4}");
        sb.AppendLine($"  Review Status:   {fraudCase.ReviewStatus}");
        sb.AppendLine($"  Analyst:         {fraudCase.AssignedAnalystId ?? "N/A"}");
        sb.AppendLine();
        sb.AppendLine("-----------------------------------------------------------");
        sb.AppendLine("  DECISION REASONING");
        sb.AppendLine("-----------------------------------------------------------");
        sb.AppendLine($"  {fraudCase.DecisionReasoning}");
        sb.AppendLine();
        sb.AppendLine("-----------------------------------------------------------");
        sb.AppendLine("  AI INVESTIGATION SUMMARY");
        sb.AppendLine("-----------------------------------------------------------");
        sb.AppendLine($"  {aiSummary}");
        sb.AppendLine();
        sb.AppendLine("-----------------------------------------------------------");
        sb.AppendLine("  RELATED TRANSACTIONS");
        sb.AppendLine("-----------------------------------------------------------");
        foreach (var txId in fraudCase.RelatedTransactionIds)
        {
            sb.AppendLine($"  - {txId}");
        }
        sb.AppendLine();
        sb.AppendLine("-----------------------------------------------------------");
        sb.AppendLine("  AUDIT TRAIL");
        sb.AppendLine("-----------------------------------------------------------");
        foreach (var audit in fraudCase.AuditTrail)
        {
            sb.AppendLine($"  [{audit.Timestamp:yyyy-MM-dd HH:mm:ss}] {audit.AgentName}: {audit.Action} - {audit.Details}");
        }
        sb.AppendLine();
        sb.AppendLine("===========================================================");
        sb.AppendLine("  CONFIDENTIAL - FOR INTERNAL USE ONLY");
        sb.AppendLine("===========================================================");
        return sb.ToString();
    }
}
