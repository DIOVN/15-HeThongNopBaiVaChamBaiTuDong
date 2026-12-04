namespace Shared.Contracts.Messaging;

/// <summary>
/// Cấu hình kết nối tới RabbitMQ Broker dùng chung cho các service.
/// </summary>
public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";
}
