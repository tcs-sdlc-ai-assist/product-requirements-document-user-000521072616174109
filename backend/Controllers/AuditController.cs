using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using backend.Dtos;
using backend.Models;
using backend.Services;

namespace backend.Controllers;

[ApiController]
[Authorize(Policy = "AdminOnly")]
[Route("api/v1/audit-logs")]
public sealed class AuditController(IAuditService audit) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<AuditLogResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuditLogResponse>>> Search([FromQuery] AuditLogQuery query, CancellationToken cancellationToken)
        => Ok(await audit.SearchAsync(Caller(), query, cancellationToken));

    private CallerContext Caller()
    {
        var subject = User.FindFirst("sub")?.Value ?? throw new ServiceException(401, "UNAUTHENTICATED", "Unauthorized", "Authentication is required.");
        return new CallerContext(subject, Role.Admin, CorrelationId());
    }

    private string? CorrelationId() => Request.Headers.TryGetValue("X-Correlation-Id", out var value) && value.Count == 1 && !string.IsNullOrWhiteSpace(value[0]) ? value[0] : null;
}