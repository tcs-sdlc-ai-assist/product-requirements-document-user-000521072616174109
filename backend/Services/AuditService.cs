using backend.Dtos;
using backend.Models;
using backend.Repositories;

namespace backend.Services;

public sealed class AuditService(IAuditRepository repository) : IAuditService
{
    public Task RecordAsync(AuditAction action, AuditStatus status, string? userId, string? actorUserId, string? targetUserId, string? correlationId, CancellationToken cancellationToken = default) =>
        repository.CreateAsync(new AuditEvent
        {
            UserId = userId,
            ActorUserId = actorUserId,
            TargetUserId = targetUserId,
            Action = action,
            Status = status,
            Timestamp = DateTime.UtcNow,
            CorrelationId = correlationId
        }, cancellationToken);

    public async Task<PagedResult<AuditLogResponse>> SearchAsync(CallerContext caller, AuditLogQuery query, CancellationToken cancellationToken = default)
    {
        RequireAdmin(caller);
        try
        {
            var result = await repository.SearchAsync(query, cancellationToken);
            await RecordAsync(AuditAction.AUDIT_LOG_READ, AuditStatus.Success, caller.UserId, caller.UserId, null, caller.CorrelationId, cancellationToken);
            return new PagedResult<AuditLogResponse>(result.Items.Select(Map).ToArray(), result.Total, result.Page, result.PageSize, result.TotalPages);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw Validation(exception.Message);
        }
    }

    private static AuditLogResponse Map(AuditEvent item) => new(item.Id, item.UserId, item.ActorUserId, item.TargetUserId, item.Action, item.Status, item.Timestamp, item.CorrelationId);
    private static void RequireAdmin(CallerContext caller)
    {
        if (!caller.IsAdmin) throw new ServiceException(403, "FORBIDDEN", "Forbidden", "Administrator access is required.");
    }

    private static ServiceException Validation(string detail) => new(422, "VALIDATION_ERROR", "Validation failed", detail);
}
