using Grading.Worker.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shared.Contracts.Enums;
using Shared.Contracts.Events;
using Shared.Data;

namespace Grading.Worker.Grading;

public enum GradingProcessOutcome
{
    Graded,
    AlreadyGraded,
    SubmissionNotFound
}

public sealed record GradingProcessResult(
    GradingProcessOutcome Outcome,
    SubmissionGradedEvent? GradedEvent = null);

/// <summary>
/// Xử lý chấm điểm một bài nộp với kiểm tra idempotency và cập nhật kết quả vào PostgreSQL.
/// </summary>
public sealed class SubmissionGradingProcessor(
    AppDbContext db,
    IGradingEngine gradingEngine,
    IGradedEventPublisher gradedEventPublisher,
    IOptions<GradingOptions> gradingOptions,
    ILogger<SubmissionGradingProcessor> logger)
{
    public async Task<GradingProcessResult> ProcessAsync(
        SubmissionSubmittedEvent message,
        CancellationToken cancellationToken = default)
    {
        var submission = await db.Submissions
            .Include(s => s.Assignment)
            .FirstOrDefaultAsync(s => s.Id == message.SubmissionId, cancellationToken);

        if (submission is null)
        {
            logger.LogWarning(
                "Submission {SubmissionId} was not found in database; skipping grading.",
                message.SubmissionId);
            return new GradingProcessResult(GradingProcessOutcome.SubmissionNotFound);
        }

        if (submission.Status == SubmissionStatus.Graded)
        {
            logger.LogInformation(
                "Submission {SubmissionId} is already Graded (Score: {Score}); skipping duplicate delivery.",
                submission.Id,
                submission.Score);
            return new GradingProcessResult(GradingProcessOutcome.AlreadyGraded);
        }

        submission.Status = SubmissionStatus.Grading;
        await db.SaveChangesAsync(cancellationToken);

        var delayMs = gradingOptions.Value.SimulatedDelayMs;
        if (delayMs > 0)
        {
            await Task.Delay(delayMs, cancellationToken);
        }

        var assignmentTitle = submission.Assignment?.Title ?? $"Assignment {submission.AssignmentId}";
        var gradingRule = submission.Assignment?.GradingRule ?? string.Empty;
        var maxScore = submission.Assignment?.MaxScore ?? 10m;

        var result = gradingEngine.Evaluate(submission.Content, gradingRule, maxScore);
        var gradedAt = DateTimeOffset.UtcNow;

        submission.Score = result.Score;
        submission.Feedback = result.Feedback;
        submission.Status = SubmissionStatus.Graded;
        submission.GradedAt = gradedAt;

        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Graded submission {SubmissionId} for student {StudentId}: Score={Score}/{MaxScore}.",
            submission.Id,
            submission.StudentId,
            result.Score,
            maxScore);

        var gradedEvent = new SubmissionGradedEvent(
            submission.Id,
            submission.AssignmentId,
            assignmentTitle,
            submission.StudentId,
            submission.Status,
            submission.Score,
            submission.Feedback ?? string.Empty,
            gradedAt);

        await gradedEventPublisher.PublishSubmissionGradedAsync(gradedEvent, cancellationToken);

        return new GradingProcessResult(GradingProcessOutcome.Graded, gradedEvent);
    }
}
