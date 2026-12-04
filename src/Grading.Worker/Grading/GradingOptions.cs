namespace Grading.Worker.Grading;

/// <summary>
/// Cấu hình cho bộ chấm bài giả lập.
/// </summary>
public sealed class GradingOptions
{
    public const string SectionName = "Grading";

    public int SimulatedDelayMs { get; set; } = 1500;
}
