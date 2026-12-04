using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Shared.Contracts.Events;
using Shared.Contracts.Messaging;

namespace Submission.Api.Messaging;

/// <summary>
/// Publisher gửi SubmissionSubmittedEvent tới RabbitMQ với exchange/queue durable và persistent message.
/// </summary>
public sealed class RabbitMqSubmissionEventPublisher(
    IOptions<RabbitMqOptions> options,
    ILogger<RabbitMqSubmissionEventPublisher> logger)
    : ISubmissionEventPublisher, IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RabbitMqOptions _options = options.Value;
    private readonly SemaphoreSlim _publishLock = new(1, 1);

    private IConnection? _connection;
    private IChannel? _channel;
    private bool _topologyDeclared;

    public async Task PublishSubmissionSubmittedAsync(
        SubmissionSubmittedEvent message,
        CancellationToken cancellationToken = default)
    {
        await _publishLock.WaitAsync(cancellationToken);
        try
        {
            var channel = await EnsureChannelAsync(cancellationToken);
            var body = JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);

            var properties = new BasicProperties
            {
                ContentType = "application/json",
                Persistent = true,
                MessageId = message.SubmissionId.ToString(),
                Type = nameof(SubmissionSubmittedEvent),
                Timestamp = new AmqpTimestamp(message.SubmittedAt.ToUnixTimeSeconds())
            };

            await channel.BasicPublishAsync(
                exchange: RabbitMqTopology.GradingExchange,
                routingKey: RabbitMqTopology.SubmissionSubmittedRoutingKey,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);

            logger.LogInformation(
                "Published {EventType} for Submission {SubmissionId} (Assignment {AssignmentId}, Student {StudentId}) to {Exchange}/{RoutingKey}.",
                nameof(SubmissionSubmittedEvent),
                message.SubmissionId,
                message.AssignmentId,
                message.StudentId,
                RabbitMqTopology.GradingExchange,
                RabbitMqTopology.SubmissionSubmittedRoutingKey);
        }
        finally
        {
            _publishLock.Release();
        }
    }

    private async Task<IChannel> EnsureChannelAsync(CancellationToken cancellationToken)
    {
        if (_connection is not { IsOpen: true })
        {
            if (_channel is not null)
            {
                await _channel.DisposeAsync();
                _channel = null;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }

            var factory = new ConnectionFactory
            {
                HostName = _options.HostName,
                Port = _options.Port,
                UserName = _options.UserName,
                Password = _options.Password,
                VirtualHost = _options.VirtualHost
            };

            _connection = await factory.CreateConnectionAsync("submission-api-publisher", cancellationToken);
            _topologyDeclared = false;
        }

        if (_channel is not { IsOpen: true })
        {
            if (_channel is not null)
            {
                await _channel.DisposeAsync();
            }

            _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
            _topologyDeclared = false;
        }

        if (!_topologyDeclared)
        {
            await _channel.ExchangeDeclareAsync(
                exchange: RabbitMqTopology.GradingExchange,
                type: ExchangeType.Direct,
                durable: true,
                autoDelete: false,
                cancellationToken: cancellationToken);

            await _channel.QueueDeclareAsync(
                queue: RabbitMqTopology.GradingRequestQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                cancellationToken: cancellationToken);

            await _channel.QueueBindAsync(
                queue: RabbitMqTopology.GradingRequestQueue,
                exchange: RabbitMqTopology.GradingExchange,
                routingKey: RabbitMqTopology.SubmissionSubmittedRoutingKey,
                cancellationToken: cancellationToken);

            _topologyDeclared = true;
        }

        return _channel;
    }

    public async ValueTask DisposeAsync()
    {
        await _publishLock.WaitAsync();
        try
        {
            if (_channel is not null)
            {
                await _channel.DisposeAsync();
                _channel = null;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
            }
        }
        finally
        {
            _publishLock.Release();
            _publishLock.Dispose();
        }
    }
}
