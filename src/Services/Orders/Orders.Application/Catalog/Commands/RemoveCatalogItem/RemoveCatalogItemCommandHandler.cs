using Comandas.Orders.Application.Abstractions;
using MediatR;

namespace Comandas.Orders.Application.Catalog.Commands.RemoveCatalogItem;

public sealed class RemoveCatalogItemCommandHandler(ICatalogRepository catalog, IUnitOfWork unitOfWork)
    : IRequestHandler<RemoveCatalogItemCommand>
{
    public async Task Handle(RemoveCatalogItemCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Already gone (e.g. the message was redelivered): nothing to do. Idempotent by design.
        var item = await catalog.GetByIdAsync(request.MenuItemId, cancellationToken);
        if (item is null)
        {
            return;
        }

        catalog.Remove(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
