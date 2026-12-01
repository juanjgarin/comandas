namespace Comandas.Kitchen.Application.Abstractions;

/// <summary>
/// Publishes an integration event to other services. Implemented with MassTransit's transactional Outbox: called
/// BEFORE <see cref="IUnitOfWork.SaveChangesAsync"/>, the message is saved in the same transaction as the change.
/// </summary>
public interface IIntegrationEventPublisher
{
    Task PublishAsync<TIntegrationEvent>(TIntegrationEvent integrationEvent, CancellationToken cancellationToken)
        where TIntegrationEvent : class;
}
