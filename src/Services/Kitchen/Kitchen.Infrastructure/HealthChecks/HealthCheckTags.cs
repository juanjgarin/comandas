namespace Comandas.Kitchen.Infrastructure.HealthChecks;

/// <summary>Tags that group health checks by the question they answer.</summary>
public static class HealthCheckTags
{
    /// <summary>
    /// "Can this instance serve requests?" — checks its dependencies (the database). Liveness runs no checks:
    /// restarting the API would not fix a database outage.
    /// </summary>
    public const string Readiness = "ready";
}
