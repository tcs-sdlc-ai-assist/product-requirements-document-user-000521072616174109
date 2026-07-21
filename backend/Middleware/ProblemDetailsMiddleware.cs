using System.Text.Json;
using Microsoft.AspNetCore.Http;
using MongoDB.Driver;
using backend.Dtos;
using backend.Services;

namespace backend.Middleware;

public sealed class ProblemDetailsMiddleware(RequestDelegate next, ILogger<ProblemDetailsMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            var (status, code, title, detail) = Map(exception);
            logger.LogError(exception, "Request failed with {StatusCode} {Code}; trace {TraceId}", status, code, context.TraceIdentifier);
            await WriteAsync(context, status, code, title, detail);
        }
    }

    public static Task WriteAsync(HttpContext context, int status, string code, string title, string detail, IReadOnlyDictionary<string, IReadOnlyList<string>>? errors = null)
    {
        var traceId = CorrelationOrTraceId(context);
        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        context.Response.Headers["X-Trace-Id"] = traceId;
        var response = new ProblemResponse($"https://api.example.com/problems/{code.ToLowerInvariant()}", title, status, code, detail, traceId, errors);
        return context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
    }

    private static (int Status, string Code, string Title, string Detail) Map(Exception exception) => exception switch
    {
        ServiceException service => (service.StatusCode, service.Code, service.Title, service.Message),
        BadHttpRequestException => (400, "MALFORMED_REQUEST", "Malformed request", "The request could not be processed."),
        JsonException => (400, "MALFORMED_REQUEST", "Malformed request", "The request body is not valid JSON."),
        MongoConnectionException or TimeoutException => (503, "DEPENDENCY_UNAVAILABLE", "Dependency unavailable", "A required service is temporarily unavailable."),
        _ => (500, "INTERNAL_ERROR", "Internal server error", "An unexpected error occurred.")
    };

    private static string CorrelationOrTraceId(HttpContext context) => context.Request.Headers.TryGetValue("X-Correlation-Id", out var correlation) && correlation.Count == 1 && !string.IsNullOrWhiteSpace(correlation[0])
        ? correlation[0]!
        : context.TraceIdentifier;
}