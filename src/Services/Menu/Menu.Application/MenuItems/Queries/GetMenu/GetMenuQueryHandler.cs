using Comandas.Menu.Application.Abstractions;
using MediatR;

namespace Comandas.Menu.Application.MenuItems.Queries.GetMenu;

/// <summary>
/// Thin on purpose: the handler does not know whether the menu comes from Redis or SQL Server. Which one is decided
/// by how <see cref="IMenuReadService"/> is composed in Infrastructure (a caching Decorator around the EF reader).
/// </summary>
public sealed class GetMenuQueryHandler(IMenuReadService reads) : IRequestHandler<GetMenuQuery, IReadOnlyList<MenuItemDto>>
{
    public Task<IReadOnlyList<MenuItemDto>> Handle(GetMenuQuery request, CancellationToken cancellationToken) =>
        reads.GetMenuAsync(cancellationToken);
}
