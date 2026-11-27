using Shared.Contracts.Enums;

namespace Shared.Contracts.Events;

/// <summary>
/// Sự kiện được Grading.Worker phát lên RabbitMQ sau khi chấm bài hoàn thành.
/// </summary>
public sealed record SubmissionGradedEvent(
    Guid SubmissionId,
    Guid AssignmentId,
    string AssignmentTitle,
    Guid StudentId,
    SubmissionStatus Status,
    decimal? Score,
    string Feedback,
    DateTimeOffset GradedAt);
