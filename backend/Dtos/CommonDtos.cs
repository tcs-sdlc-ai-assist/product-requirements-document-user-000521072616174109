namespace backend.Dtos;

public record PagedResult<T>(
    IReadOnlyList<T> Items,
    long Total,
    int Page,
    int PageSize,
    int TotalPages);

public record ProblemResponse(
    string Type,
    string Title,
    int Status,
    string Code,
    string Detail,
    string TraceId,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Errors = null);

public record HealthResponse(string Status);
