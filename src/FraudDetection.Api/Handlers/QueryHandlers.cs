namespace FraudDetection.Api.Handlers;

using FraudDetection.Api.Queries;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

public class GetAccountRiskHandler : IRequestHandler<GetAccountRiskQuery, AccountRiskResponse?>
{
    private readonly ICosmosDbRepository<AccountProfile> _accountProfileRepo;
    private readonly ILogger<GetAccountRiskHandler> _logger;

    public GetAccountRiskHandler(
        ICosmosDbRepository<AccountProfile> accountProfileRepo,
        ILogger<GetAccountRiskHandler> logger)
    {
        _accountProfileRepo = accountProfileRepo;
        _logger = logger;
    }

    public async Task<AccountRiskResponse?> Handle(GetAccountRiskQuery request, CancellationToken cancellationToken)
    {
        var profile = await _accountProfileRepo.GetByIdAsync(request.AccountId, request.AccountId, cancellationToken);
        if (profile == null) return null;

        return new AccountRiskResponse
        {
            AccountId = profile.AccountId,
            Status = profile.Status,
            CurrentRiskLevel = profile.CurrentRiskLevel,
            CompositeRiskScore = profile.CompositeRiskScore,
            FlagCount = profile.FlagCount,
            LastFlaggedAt = profile.LastFlaggedAt
        };
    }
}

public class GetPendingReviewsHandler : IRequestHandler<GetPendingReviewsQuery, List<ReviewTask>>
{
    private readonly IHumanInTheLoopAgent _hitlAgent;

    public GetPendingReviewsHandler(IHumanInTheLoopAgent hitlAgent)
    {
        _hitlAgent = hitlAgent;
    }

    public async Task<List<ReviewTask>> Handle(GetPendingReviewsQuery request, CancellationToken cancellationToken)
    {
        return await _hitlAgent.GetPendingReviewsAsync(cancellationToken);
    }
}

public class GetAuditTrailHandler : IRequestHandler<GetAuditTrailQuery, List<AuditEntry>>
{
    private readonly IAuditRepository _auditRepository;

    public GetAuditTrailHandler(IAuditRepository auditRepository)
    {
        _auditRepository = auditRepository;
    }

    public async Task<List<AuditEntry>> Handle(GetAuditTrailQuery request, CancellationToken cancellationToken)
    {
        var entries = await _auditRepository.GetByAccountIdAsync(request.AccountId, cancellationToken);
        return entries.ToList();
    }
}

public class GetFraudCaseHandler : IRequestHandler<GetFraudCaseQuery, FraudCase?>
{
    private readonly ICosmosDbRepository<FraudCase> _fraudCaseRepo;

    public GetFraudCaseHandler(ICosmosDbRepository<FraudCase> fraudCaseRepo)
    {
        _fraudCaseRepo = fraudCaseRepo;
    }

    public async Task<FraudCase?> Handle(GetFraudCaseQuery request, CancellationToken cancellationToken)
    {
        var cases = await _fraudCaseRepo.QueryAsync(
            "SELECT * FROM c WHERE c.Id = @caseId",
            new Dictionary<string, object> { { "caseId", request.CaseId } },
            cancellationToken);
        return cases.FirstOrDefault();
    }
}
