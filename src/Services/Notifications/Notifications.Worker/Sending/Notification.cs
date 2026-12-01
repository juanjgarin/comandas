namespace Comandas.Notifications.Worker.Sending;

/// <summary>A message for a person, independent of how it is delivered (email, SMS, a pager...).</summary>
public sealed record Notification(string Recipient, string Subject, string Body);
