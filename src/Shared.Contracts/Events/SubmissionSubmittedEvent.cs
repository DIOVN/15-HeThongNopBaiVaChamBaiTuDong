namespace Shared.Contracts.Events;

/// <summary>
/// Sự kiện được Submission.Api phát lên RabbitMQ khi sinh viên nộp bài thành công.
/// </summary>
public sealed record SubmissionSubmittedEvent(
    Guid SubmissionId,
    Guid AssignmentId,
    Guid StudentId,
    string Content,
    DateTimeOffset SubmittedAt);
