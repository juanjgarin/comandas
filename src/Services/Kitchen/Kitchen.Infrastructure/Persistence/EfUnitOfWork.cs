using Comandas.Kitchen.Application.Abstractions;

namespace Comandas.Kitchen.Infrastructure.Persistence;

/// <summary>Unit of Work over EF Core: every change tracked during the request is saved in ONE transaction.</summary>
internal sealed class EfUnitOfWork(KitchenDbContext context) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
