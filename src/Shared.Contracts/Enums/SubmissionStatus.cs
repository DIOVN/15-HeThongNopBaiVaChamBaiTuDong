namespace Shared.Contracts.Enums;

/// <summary>
/// Trạng thái xử lý của một bài nộp trong vòng đời chấm tự động.
/// </summary>
public enum SubmissionStatus
{
    Submitted = 0,
    Grading = 1,
    Graded = 2,
    Failed = 3
}
