namespace Comandas.Notifications.Worker.Sending;

/// <summary>Who is told ("Notifications" configuration section).</summary>
public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    /// <summary>The floor staff's shared address: whoever is free takes the dish to the table.</summary>
    public string FloorStaffRecipient { get; init; } = "floor@comandas.example";
}
