namespace FraudDetection.Api.Controllers;

using FraudDetection.Api.Commands;
using FraudDetection.Api.Queries;
using FraudDetection.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/fraud")]
public class FraudDetectionController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<FraudDetectionController> _logger;

    public FraudDetectionController(IMediator mediator, ILogger<FraudDetectionController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Detect fraud on a transaction. Runs the full agent pipeline synchronously.
    /// </summary>
    [HttpPost("detect")]
    [ProducesResponseType(typeof(DetectFraudResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DetectFraud([FromBody] Transaction transaction, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(transaction.AccountId))
            return BadRequest("AccountId is required");

        _logger.LogInformation("API: Fraud detection requested for transaction {TransactionId}, account {AccountId}",
            transaction.Id, transaction.AccountId);

        var result = await _mediator.Send(new DetectFraudCommand(transaction), cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Get account risk profile.
    /// </summary>
    [HttpGet("risk/{accountId}")]
    [ProducesResponseType(typeof(AccountRiskResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAccountRisk(string accountId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetAccountRiskQuery(accountId), cancellationToken);
        if (result == null) return NotFound($"Account {accountId} not found");
        return Ok(result);
    }

    /// <summary>
    /// Get fraud case details.
    /// </summary>
    [HttpGet("case/{caseId}")]
    [ProducesResponseType(typeof(FraudCase), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFraudCase(string caseId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetFraudCaseQuery(caseId), cancellationToken);
        if (result == null) return NotFound($"Fraud case {caseId} not found");
        return Ok(result);
    }

    /// <summary>
    /// Get audit trail for an account.
    /// </summary>
    [HttpGet("audit/{accountId}")]
    [ProducesResponseType(typeof(List<AuditEntry>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuditTrail(string accountId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetAuditTrailQuery(accountId), cancellationToken);
        return Ok(result);
    }
}
