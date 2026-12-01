using Comandas.Menu.Application.Abstractions;

namespace Comandas.Menu.Infrastructure.Persistence;

/// <summary>Unit of Work over EF Core: every change tracked during the request is saved in ONE transaction.</summary>
internal sealed class EfUnitOfWork(MenuDbContext context) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) => context.SaveChangesAsync(cancellationToken);
}
