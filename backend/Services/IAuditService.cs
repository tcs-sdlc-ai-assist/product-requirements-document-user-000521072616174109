using backend.Dtos;
using backend.Models;

namespace backend.Services;

public interface IAuditService
{
    Task RecordAsync(AuditAction action, AuditStatus status, string? userId, string? actorUserId, string? targetUserId, string? correlationId, CancellationToken cancellationToken = default);
    Task<PagedResult<AuditLogResponse>> SearchAsync(CallerContext caller, AuditLogQuery query, CancellationToken cancellationToken = default);
}
