using Comandas.Menu.Domain.MenuItems;

namespace Comandas.Menu.Application.Abstractions;

/// <summary>The menu's items (dishes and combos). The whole menu is small, so it is loaded as one tree.</summary>
public interface IMenuItemRepository
{
    Task<IReadOnlyList<MenuItem>> GetAllAsync(CancellationToken cancellationToken);

    Task<MenuItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    void Add(MenuItem item);

    void Remove(MenuItem item);
}
