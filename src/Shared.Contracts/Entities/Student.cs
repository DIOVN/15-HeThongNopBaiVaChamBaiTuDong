namespace Shared.Contracts.Entities;

/// <summary>
/// Thông tin sinh viên tham gia nộp bài.
/// </summary>
public sealed class Student
{
    public Guid Id { get; set; }
    public required string StudentCode { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Submission> Submissions { get; set; } = [];
}
