using backend.Dtos;
using backend.Models;

namespace backend.Repositories;

public interface IAuditRepository
{
    Task CreateAsync(AuditEvent auditEvent, CancellationToken cancellationToken = default);
    Task<PagedResult<AuditEvent>> SearchAsync(AuditLogQuery query, CancellationToken cancellationToken = default);
}