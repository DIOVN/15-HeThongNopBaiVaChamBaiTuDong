using Shared.Contracts.Events;

namespace Grading.Worker.Messaging;

/// <summary>
/// Phát sự kiện chấm bài hoàn thành lên RabbitMQ cho Notification.Service.
/// </summary>
public interface IGradedEventPublisher
{
    Task PublishSubmissionGradedAsync(
        SubmissionGradedEvent message,
        CancellationToken cancellationToken = default);
}
