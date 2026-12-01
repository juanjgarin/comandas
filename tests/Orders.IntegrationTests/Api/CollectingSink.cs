using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace Comandas.Orders.IntegrationTests.Api;

/// <summary>
/// A Serilog sink that keeps every event in memory. The API picks it up through <c>ReadFrom.Services</c>,
/// so tests see exactly the structured events the console would receive.
/// </summary>
internal sealed class CollectingSink : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public IReadOnlyCollection<LogEvent> Events => _events;

    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

    /// <summary>
    /// Waits briefly for an event: the request-logging middleware writes its event as the request ends, which can
    /// be a moment after the client already has the response.
    /// </summary>
    public async Task<LogEvent> WaitForAsync(Func<LogEvent, bool> match, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var found = _events.FirstOrDefault(match);
            if (found is not null)
            {
                return found;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20), cancellationToken);
        }

        throw new TimeoutException("The expected log event was not written.");
    }
}
