namespace Comandas.Orders.Application.Abstractions;

/// <summary>
/// Publishes an integration event (a <c>Comandas.Contracts</c> record) to whoever subscribes, in other services.
/// Application knows only this port; Infrastructure implements it with MassTransit + RabbitMQ (Dependency Inversion).
/// </summary>
public interface IIntegrationEventPublisher
{
    Task PublishAsync<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TIntegrationEvent : class;
}
