namespace Comandas.Kitchen.Application.Abstractions;

/// <summary>Commits every change of one use case atomically (Unit of Work).</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
