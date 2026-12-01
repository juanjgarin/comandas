namespace Comandas.Kitchen.Infrastructure.Messaging;

/// <summary>Connection to the message broker ("RabbitMq" configuration section; the password comes from secrets).</summary>
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string Host { get; init; } = "localhost";

    public string VirtualHost { get; init; } = "/";

    public string Username { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;
}
