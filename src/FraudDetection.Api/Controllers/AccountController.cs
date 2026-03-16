namespace FraudDetection.Api.Controllers;

using FraudDetection.Api.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/account")]
public class AccountController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<AccountController> _logger;

    public AccountController(IMediator mediator, ILogger<AccountController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Suspend an account for investigation.
    /// </summary>
    [HttpPost("suspend")]
    [ProducesResponseType(typeof(SuspendAccountResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SuspendAccount([FromBody] SuspendAccountRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.AccountId))
            return BadRequest("AccountId is required");

        _logger.LogInformation("API: Account suspension requested for {AccountId}", request.AccountId);

        var result = await _mediator.Send(
            new SuspendAccountCommand(request.AccountId, request.Reason), cancellationToken);

        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>
    /// Close an account due to confirmed fraud.
    /// </summary>
    [HttpPost("close")]
    [ProducesResponseType(typeof(CloseAccountResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CloseAccount([FromBody] CloseAccountRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.AccountId))
            return BadRequest("AccountId is required");

        _logger.LogInformation("API: Account closure requested for {AccountId}", request.AccountId);

        var result = await _mediator.Send(
            new CloseAccountCommand(request.AccountId, request.CaseId, request.Reason), cancellationToken);

        return result.Success ? Ok(result) : BadRequest(result);
    }
}

public record SuspendAccountRequest
{
    public string AccountId { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
}

public record CloseAccountRequest
{
    public string AccountId { get; init; } = string.Empty;
    public Guid CaseId { get; init; }
    public string Reason { get; init; } = string.Empty;
}
