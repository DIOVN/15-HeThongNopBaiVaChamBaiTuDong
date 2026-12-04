using Shared.Contracts.Events;

namespace Submission.Api.Messaging;

/// <summary>
/// Phát sự kiện nộp bài lên message broker để Grading.Worker xử lý bất đồng bộ.
/// </summary>
public interface ISubmissionEventPublisher
{
    Task PublishSubmissionSubmittedAsync(
        SubmissionSubmittedEvent message,
        CancellationToken cancellationToken = default);
}
