using System.ComponentModel.DataAnnotations;
using backend.Models;

namespace backend.Dtos;

public record AuditLogResponse(
    string Id,
    string? UserId,
    string? ActorUserId,
    string? TargetUserId,
    AuditAction Action,
    AuditStatus Status,
    DateTime Timestamp,
    string? CorrelationId);

public record AuditLogQuery(
    [Range(1, int.MaxValue)] int Page = 1,
    [Range(1, 100)] int PageSize = 20,
    AuditAction? Action = null,
    AuditStatus? Status = null,
    [RegularExpression("^[a-fA-F0-9]{24}$")] string? UserId = null,
    DateTime? From = null,
    DateTime? To = null,
    string SortOrder = "desc");
