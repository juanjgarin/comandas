namespace Comandas.Menu.API.Contracts;

// HTTP request/response bodies of the Menu API, kept apart from the commands they become.

public sealed record CreateDishRequest(string Name, decimal Price, bool IsTwoForOneEligible);

public sealed record CreateComboRequest(string Name, decimal DiscountPercentage, IReadOnlyList<ComboComponentRequest> Components);

public sealed record ComboComponentRequest(Guid MenuItemId, int Quantity);

public sealed record ChangePriceRequest(decimal Price);

public sealed record CreatedResponse(Guid Id);
