using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using MongoDB.Driver;
using backend.Data;
using backend.Dtos;
using backend.Middleware;
using backend.Models;
using backend.Repositories;
using backend.Services;

var builder = WebApplication.CreateBuilder(args);

var jwtSecret = builder.Configuration["Jwt:Secret"];
var jwtIssuer = builder.Configuration["Jwt:Issuer"];
var jwtAudience = builder.Configuration["Jwt:Audience"];
var seedOnStartup = builder.Configuration.GetValue("Seed:OnStartup", false);
if (string.IsNullOrWhiteSpace(jwtSecret) || Encoding.UTF8.GetByteCount(jwtSecret) < 32 || string.IsNullOrWhiteSpace(jwtIssuer) || string.IsNullOrWhiteSpace(jwtAudience))
{
    throw new InvalidOperationException("Jwt:Secret, Jwt:Issuer, and Jwt:Audience must be configured; the HS256 secret must contain at least 32 bytes.");
}

var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options => options.AddPolicy("Spa", policy =>
{
    if (allowedOrigins.Length > 0)
    {
        policy.WithOrigins(allowedOrigins);
    }
    policy.AllowAnyHeader().AllowAnyMethod().WithExposedHeaders("ETag", "X-Trace-Id");
}));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = ClaimTypes.Role
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                var subject = context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                var roles = context.Principal?.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToArray() ?? [];
                if (string.IsNullOrWhiteSpace(subject) || roles.Length != 1 || !Enum.TryParse<Role>(roles[0], ignoreCase: false, out _))
                {
                    context.Fail("The access token has invalid claims.");
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options => options.AddPolicy("AdminOnly", policy => policy.RequireAuthenticatedUser().RequireRole(Role.Admin.ToString())));

builder.Services.AddSingleton<MongoDbContext>();
builder.Services.AddSingleton<IUserRepository, UserRepository>();
builder.Services.AddSingleton<IAuditRepository, AuditRepository>();
builder.Services.AddSingleton<IFieldProtector, FieldProtector>();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddSingleton<IAuditService, AuditService>();
builder.Services.AddSingleton<IUserService, UserService>();
builder.Services.AddSingleton<IProfileService, ProfileService>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    });
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .ToDictionary(
                entry => string.IsNullOrEmpty(entry.Key) ? "request" : char.ToLowerInvariant(entry.Key[0]) + entry.Key[1..],
                entry => (IReadOnlyList<string>)entry.Value!.Errors.Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "The supplied value is invalid." : error.ErrorMessage).ToArray());
        var httpContext = context.HttpContext;
        return new ObjectResult(new ProblemResponse("https://api.example.com/problems/validation", "Validation failed", 422, "VALIDATION_ERROR", "One or more fields are invalid.", httpContext.TraceIdentifier, errors))
        {
            StatusCode = StatusCodes.Status422UnprocessableEntity,
            ContentTypes = { "application/problem+json" }
        };
    };
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseMiddleware<ProblemDetailsMiddleware>();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("Spa");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new HealthResponse("healthy"))).AllowAnonymous();
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<MongoDbContext>();
    var protector = services.GetRequiredService<IFieldProtector>();
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    try
    {
        await MongoIndexes.CreateAsync(context);
        if (seedOnStartup)
        {
            await SeedData.SeedAsync(context, protector, logger);
        }
        else
        {
            logger.LogInformation("Startup seed is disabled by Seed:OnStartup.");
        }
    }
    catch (MongoException exception)
    {
        logger.LogWarning(exception, "MongoDB startup initialization was unavailable; the API will return dependency-safe errors until it recovers.");
    }
}

app.Run();
