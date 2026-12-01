using Comandas.Orders.Application.Abstractions;

namespace Comandas.Orders.Application.Tests.Fakes;

/// <summary>Remembers every integration event "published", instead of sending it to a broker.</summary>
internal sealed class RecordingIntegrationEventPublisher : IIntegrationEventPublisher
{
    private readonly List<object> _published = [];

    public IReadOnlyList<object> Published => _published;

    public Task PublishAsync<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TIntegrationEvent : class
    {
        _published.Add(integrationEvent);
        return Task.CompletedTask;
    }
}
