using Comandas.Kitchen.Application.Abstractions;
using MassTransit;

namespace Comandas.Kitchen.Infrastructure.Messaging;

/// <summary>
/// Adapter from the Application port to MassTransit. MassTransit publishes each message type to its own RabbitMQ
/// exchange (named after the contract type); every service that subscribes gets its own queue bound to it.
/// </summary>
internal sealed class MassTransitIntegrationEventPublisher(IPublishEndpoint publishEndpoint) : IIntegrationEventPublisher
{
    public Task PublishAsync<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TIntegrationEvent : class =>
        publishEndpoint.Publish(integrationEvent, cancellationToken);
}
