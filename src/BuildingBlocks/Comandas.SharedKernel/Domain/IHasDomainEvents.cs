namespace Comandas.SharedKernel.Domain;

/// <summary>
/// Something that collects domain events until they are dispatched. Non-generic on purpose: the Unit of Work
/// can find every aggregate with pending events whatever the type of its id.
/// </summary>
public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
