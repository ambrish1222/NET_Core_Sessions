using Microsoft.Extensions.Diagnostics.HealthChecks;
using TaskMaster.Api.Infrastructure.Data;

namespace TaskMaster.Api.Health;

/// <summary>
/// Slide 21: "monitor application health". A health check answers one question for a load balancer or a monitoring tool:
/// can this instance do its job? The response says only Healthy / Unhealthy; the reason goes to the log, not to the caller.
/// </summary>
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly TaskDbContext _db;
    private readonly ILogger<DatabaseHealthCheck> _logger;

    public DatabaseHealthCheck(TaskDbContext db, ILogger<DatabaseHealthCheck> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy("Database is reachable.")
                : HealthCheckResult.Unhealthy("Database is not reachable.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database health check failed");
            return HealthCheckResult.Unhealthy("Database is not reachable.");
        }
    }
}
