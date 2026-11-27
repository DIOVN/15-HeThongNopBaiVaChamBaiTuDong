using Shared.Contracts.Enums;

namespace Shared.Contracts.Entities;

/// <summary>
/// Bản ghi bài nộp và kết quả chấm của sinh viên.
/// </summary>
public sealed class Submission
{
    public Guid Id { get; set; }
    public Guid AssignmentId { get; set; }
    public Guid StudentId { get; set; }
    public required string Content { get; set; }
    public DateTimeOffset SubmittedAt { get; set; } = DateTimeOffset.UtcNow;
    public SubmissionStatus Status { get; set; } = SubmissionStatus.Submitted;
    public decimal? Score { get; set; }
    public string? Feedback { get; set; }
    public DateTimeOffset? GradedAt { get; set; }

    public Assignment? Assignment { get; set; }
    public Student? Student { get; set; }
}
