using System.Text.Json;
using Grading.Worker.Grading;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Contracts.Events;
using Shared.Contracts.Messaging;

namespace Grading.Worker;

/// <summary>
/// BackgroundService lắng nghe hàng đợi chấm bài từ RabbitMQ với cơ chế manual ack.
/// </summary>
public sealed class Worker(
    IServiceScopeFactory scopeFactory,
    IOptions<RabbitMqOptions> rabbitOptions,
    ILogger<Worker> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RabbitMqOptions _rabbitOptions = rabbitOptions.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _rabbitOptions.HostName,
            Port = _rabbitOptions.Port,
            UserName = _rabbitOptions.UserName,
            Password = _rabbitOptions.Password,
            VirtualHost = _rabbitOptions.VirtualHost
        };

        await using var connection = await factory.CreateConnectionAsync("grading-worker-consumer", stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(
            exchange: RabbitMqTopology.GradingExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: RabbitMqTopology.GradingRequestQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);

        await channel.QueueBindAsync(
            queue: RabbitMqTopology.GradingRequestQueue,
            exchange: RabbitMqTopology.GradingExchange,
            routingKey: RabbitMqTopology.SubmissionSubmittedRoutingKey,
            cancellationToken: stoppingToken);

        // PrefetchCount = 1 giúp chia tải đều khi chạy nhiều instance Grading.Worker (Competing Consumers).
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            await HandleMessageAsync(channel, ea, stoppingToken);
        };

        await channel.BasicConsumeAsync(
            queue: RabbitMqTopology.GradingRequestQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        logger.LogInformation(
            "Grading.Worker listening on RabbitMQ queue '{Queue}' ({Host}:{Port}).",
            RabbitMqTopology.GradingRequestQueue,
            _rabbitOptions.HostName,
            _rabbitOptions.Port);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Grading.Worker shutting down gracefully.");
        }
    }

    private async Task HandleMessageAsync(
        IChannel channel,
        BasicDeliverEventArgs ea,
        CancellationToken stoppingToken)
    {
        SubmissionSubmittedEvent? submittedEvent;
        try
        {
            submittedEvent = JsonSerializer.Deserialize<SubmissionSubmittedEvent>(ea.Body.Span, JsonOptions);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Invalid JSON payload on delivery tag {DeliveryTag}; rejecting without requeue.", ea.DeliveryTag);
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            return;
        }

        if (submittedEvent is null)
        {
            logger.LogWarning("Null payload on delivery tag {DeliveryTag}; rejecting without requeue.", ea.DeliveryTag);
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<SubmissionGradingProcessor>();

            var result = await processor.ProcessAsync(submittedEvent, stoppingToken);
            if (result.Outcome == GradingProcessOutcome.SubmissionNotFound)
            {
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                return;
            }

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host đang dừng; không ack để RabbitMQ giao lại message sau.
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Failed to grade submission {SubmissionId} (delivery tag {DeliveryTag}); requeuing.",
                submittedEvent.SubmissionId,
                ea.DeliveryTag);

            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
        }
    }
}
