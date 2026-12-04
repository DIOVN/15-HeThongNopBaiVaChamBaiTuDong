using Grading.Worker.Grading;
using Grading.Worker.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shared.Contracts.Entities;
using Shared.Contracts.Enums;
using Shared.Contracts.Events;
using Shared.Data;

namespace Grading.Worker.Tests;

public sealed class SubmissionGradingProcessorTests
{
    [Fact]
    public async Task ProcessAsync_WithSubmittedSubmission_GradesUpdatesDbAndPublishesGradedEvent()
    {
        await using var db = CreateInMemoryDbContext();
        await SeedData.EnsureSeededAsync(db);

        var assignment = SeedData.DefaultAssignments[0];
        var student = SeedData.DefaultStudents[0];
        var submission = new Submission
        {
            Id = Guid.NewGuid(),
            AssignmentId = assignment.Id,
            StudentId = student.Id,
            Content = "RabbitMQ dùng Exchange định tuyến qua Routing Key vào Queue và gửi Ack sau khi xử lý xong bài nộp.",
            SubmittedAt = DateTimeOffset.UtcNow,
            Status = SubmissionStatus.Submitted
        };
        db.Submissions.Add(submission);
        await db.SaveChangesAsync();

        var publisher = new RecordingGradedEventPublisher();
        var processor = CreateProcessor(db, publisher);

        var submittedEvent = new SubmissionSubmittedEvent(
            submission.Id,
            submission.AssignmentId,
            submission.StudentId,
            submission.Content,
            submission.SubmittedAt);

        var outcome = await processor.ProcessAsync(submittedEvent);

        Assert.Equal(GradingProcessOutcome.Graded, outcome.Outcome);
        Assert.NotNull(outcome.GradedEvent);

        var updated = await db.Submissions.FindAsync(submission.Id);
        Assert.NotNull(updated);
        Assert.Equal(SubmissionStatus.Graded, updated.Status);
        Assert.Equal(10.00m, updated.Score);
        Assert.NotNull(updated.Feedback);
        Assert.NotNull(updated.GradedAt);

        Assert.Single(publisher.PublishedEvents);
        var published = publisher.PublishedEvents[0];
        Assert.Equal(submission.Id, published.SubmissionId);
        Assert.Equal(assignment.Id, published.AssignmentId);
        Assert.Equal(assignment.Title, published.AssignmentTitle);
        Assert.Equal(student.Id, published.StudentId);
        Assert.Equal(SubmissionStatus.Graded, published.Status);
        Assert.Equal(10.00m, published.Score);
    }

    [Fact]
    public async Task ProcessAsync_WhenAlreadyGraded_IsIdempotentAndDoesNotPublishDuplicateEvent()
    {
        await using var db = CreateInMemoryDbContext();
        await SeedData.EnsureSeededAsync(db);

        var assignment = SeedData.DefaultAssignments[0];
        var student = SeedData.DefaultStudents[0];
        var originalGradedAt = DateTimeOffset.UtcNow.AddMinutes(-5);

        var submission = new Submission
        {
            Id = Guid.NewGuid(),
            AssignmentId = assignment.Id,
            StudentId = student.Id,
            Content = "Nội dung đã được chấm trước đó.",
            SubmittedAt = originalGradedAt.AddMinutes(-1),
            Status = SubmissionStatus.Graded,
            Score = 8.50m,
            Feedback = "Đã chấm lần đầu.",
            GradedAt = originalGradedAt
        };
        db.Submissions.Add(submission);
        await db.SaveChangesAsync();

        var publisher = new RecordingGradedEventPublisher();
        var processor = CreateProcessor(db, publisher);

        var submittedEvent = new SubmissionSubmittedEvent(
            submission.Id,
            submission.AssignmentId,
            submission.StudentId,
            submission.Content,
            submission.SubmittedAt);

        var outcome = await processor.ProcessAsync(submittedEvent);

        Assert.Equal(GradingProcessOutcome.AlreadyGraded, outcome.Outcome);
        Assert.Null(outcome.GradedEvent);
        Assert.Empty(publisher.PublishedEvents);

        var persisted = await db.Submissions.FindAsync(submission.Id);
        Assert.NotNull(persisted);
        Assert.Equal(8.50m, persisted.Score);
        Assert.Equal("Đã chấm lần đầu.", persisted.Feedback);
        Assert.Equal(originalGradedAt, persisted.GradedAt);
    }

    [Fact]
    public async Task ProcessAsync_WhenSubmissionNotFound_ReturnsNotFoundAndDoesNotPublish()
    {
        await using var db = CreateInMemoryDbContext();
        var publisher = new RecordingGradedEventPublisher();
        var processor = CreateProcessor(db, publisher);

        var submittedEvent = new SubmissionSubmittedEvent(
            Guid.NewGuid(),
            SeedData.DefaultAssignments[0].Id,
            SeedData.DefaultStudents[0].Id,
            "Nội dung bất kỳ",
            DateTimeOffset.UtcNow);

        var outcome = await processor.ProcessAsync(submittedEvent);

        Assert.Equal(GradingProcessOutcome.SubmissionNotFound, outcome.Outcome);
        Assert.Null(outcome.GradedEvent);
        Assert.Empty(publisher.PublishedEvents);
    }

    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"grading-worker-test-{Guid.NewGuid()}")
            .Options;

        return new AppDbContext(options);
    }

    private static SubmissionGradingProcessor CreateProcessor(
        AppDbContext db,
        RecordingGradedEventPublisher publisher)
    {
        return new SubmissionGradingProcessor(
            db,
            new SimulatedGradingEngine(),
            publisher,
            Options.Create(new GradingOptions { SimulatedDelayMs = 0 }),
            NullLogger<SubmissionGradingProcessor>.Instance);
    }

    private sealed class RecordingGradedEventPublisher : IGradedEventPublisher
    {
        public List<SubmissionGradedEvent> PublishedEvents { get; } = [];

        public Task PublishSubmissionGradedAsync(
            SubmissionGradedEvent message,
            CancellationToken cancellationToken = default)
        {
            PublishedEvents.Add(message);
            return Task.CompletedTask;
        }
    }
}
