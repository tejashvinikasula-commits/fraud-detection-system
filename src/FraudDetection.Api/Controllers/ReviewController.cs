namespace FraudDetection.Api.Controllers;

using FraudDetection.Api.Commands;
using FraudDetection.Api.Queries;
using FraudDetection.Domain.Entities;
using FraudDetection.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/review")]
public class ReviewController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ILogger<ReviewController> _logger;

    public ReviewController(IMediator mediator, ILogger<ReviewController> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    /// <summary>
    /// Get all pending review tasks for analysts.
    /// </summary>
    [HttpGet("pending")]
    [ProducesResponseType(typeof(List<ReviewTask>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPendingReviews(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetPendingReviewsQuery(), cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Submit analyst review decision.
    /// </summary>
    [HttpPost("submit")]
    [ProducesResponseType(typeof(SubmitReviewResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SubmitReview([FromBody] SubmitReviewRequest request, CancellationToken cancellationToken)
    {
        if (request.TaskId == Guid.Empty)
            return BadRequest("TaskId is required");

        _logger.LogInformation("API: Review submission for task {TaskId} by analyst {AnalystId}",
            request.TaskId, request.AnalystId);

        var result = await _mediator.Send(
            new SubmitReviewCommand(request.TaskId, request.ApprovedDecision, request.AnalystNotes, request.AnalystId),
            cancellationToken);

        return result.Success ? Ok(result) : BadRequest(result);
    }
}

public record SubmitReviewRequest
{
    public Guid TaskId { get; init; }
    public FraudDecision ApprovedDecision { get; init; }
    public string AnalystNotes { get; init; } = string.Empty;
    public string AnalystId { get; init; } = string.Empty;
}
