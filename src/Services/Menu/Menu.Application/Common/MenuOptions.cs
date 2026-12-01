namespace Comandas.Menu.Application.Common;

/// <summary>Menu-wide settings, bound from the "Menu" configuration section.</summary>
public sealed class MenuOptions
{
    public const string SectionName = "Menu";

    /// <summary>ISO 4217 currency of every price on the menu (must match the Orders service's currency).</summary>
    public string Currency { get; init; } = "EUR";
}
