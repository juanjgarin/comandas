using System.Globalization;

namespace Comandas.ServiceDefaults;

/// <summary>
/// Lets the app's own executable act as the container health probe: <c>dotnet Orders.API.dll --health-probe</c>
/// calls this app's health endpoint on localhost and exits with 0 (healthy) or 1 (not healthy).
/// </summary>
/// <remarks>
/// Why (step 4.11): the runtime image has no shell and no curl (decision D8, chiseled), so Docker cannot run the
/// usual <c>curl -f http://localhost:8080/health/ready</c>. Instead of adding a tool to the image, the program
/// already inside it does the check. It returns before any host is built, so a probe costs one HTTP call.
/// </remarks>
public static class HealthProbe
{
    public const string Argument = "--health-probe";

    private const string DefaultPath = "/health/ready";

    /// <summary>Whether the process was started as a probe (first argument) rather than as the app.</summary>
    public static bool IsRequested(string[] args) => args is [Argument, ..];

    /// <summary>
    /// Calls <c>http://localhost:{port}{path}</c>; the path is the second argument (default <c>/health/ready</c>),
    /// the port the first one in ASPNETCORE_HTTP_PORTS (8080 in the .NET images). Returns the exit code.
    /// </summary>
    public static async Task<int> RunAsync(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var path = args.Length > 1 ? args[1] : DefaultPath;
        if (!path.StartsWith('/'))
        {
            // A wrong healthcheck definition must be visible in "docker inspect", not a stack trace.
            await Console.Error.WriteLineAsync($"Health probe path must start with '/' (was '{path}').");
            return 1;
        }

        var port = (Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") ?? "8080")
            .Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)[0];
        return await CheckAsync(new Uri(string.Create(CultureInfo.InvariantCulture, $"http://localhost:{port}{path}")));
    }

    /// <summary>0 when <paramref name="url"/> answers with a success status within 3 seconds, 1 otherwise.</summary>
    public static async Task<int> CheckAsync(Uri url)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try
        {
            using var response = await client.GetAsync(url);
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return 1; // not listening yet, or too slow: unhealthy, which is exactly what the probe reports
        }
    }
}
