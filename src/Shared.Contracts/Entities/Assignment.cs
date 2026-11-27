namespace Shared.Contracts.Entities;

/// <summary>
/// Thông tin bài tập và quy tắc chấm tự động giả lập.
/// </summary>
public sealed class Assignment
{
    public Guid Id { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public decimal MaxScore { get; set; } = 10m;
    public required string GradingRule { get; set; }
    public DateTimeOffset? DueDate { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Submission> Submissions { get; set; } = [];
}
