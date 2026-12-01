namespace Comandas.Kitchen.Infrastructure.Persistence;

/// <summary>How long the API waits for its database at startup ("Database" configuration section).</summary>
public sealed class DatabaseStartupOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Total time to keep retrying the startup migration while SQL Server is not reachable yet. After it, the API
    /// stops with a clear error and the orchestrator decides (e.g. restart it).
    /// </summary>
    public TimeSpan StartupTimeout { get; init; } = TimeSpan.FromSeconds(90);
}
