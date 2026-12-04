using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Dtos;
using Shared.Contracts.Entities;
using Shared.Contracts.Enums;
using Shared.Contracts.Events;
using Shared.Data;
using Submission.Api.Messaging;

namespace Submission.Api.Services;

public interface ISubmissionService
{
    Task<IReadOnlyList<AssignmentDto>> GetAssignmentsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StudentDto>> GetStudentsAsync(CancellationToken cancellationToken = default);
    Task<SubmissionCreateResult> CreateSubmissionAsync(Guid assignmentId, CreateSubmissionRequest request, CancellationToken cancellationToken = default);
    Task<SubmissionResponse?> GetSubmissionByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SubmissionResponse>?> GetSubmissionsByStudentAsync(Guid studentId, CancellationToken cancellationToken = default);
}

public sealed record SubmissionCreateResult(
    SubmissionResponse? Submission,
    string? NotFoundMessage,
    IDictionary<string, string[]>? ValidationErrors)
{
    public bool IsSuccess => Submission is not null;
    public bool IsNotFound => NotFoundMessage is not null;
    public bool IsValidationError => ValidationErrors is not null;
}

/// <summary>
/// Xử lý nghiệp vụ tra cứu bài tập và tiếp nhận bài nộp của sinh viên.
/// </summary>
public sealed class SubmissionService(
    AppDbContext db,
    ISubmissionEventPublisher publisher,
    ILogger<SubmissionService> logger) : ISubmissionService
{
    private const int MaxContentLength = 20_000;

    public async Task<IReadOnlyList<AssignmentDto>> GetAssignmentsAsync(CancellationToken cancellationToken = default)
    {
        return await db.Assignments
            .AsNoTracking()
            .OrderBy(a => a.CreatedAt)
            .Select(a => new AssignmentDto(
                a.Id,
                a.Title,
                a.Description,
                a.MaxScore,
                a.DueDate,
                a.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StudentDto>> GetStudentsAsync(CancellationToken cancellationToken = default)
    {
        return await db.Students
            .AsNoTracking()
            .OrderBy(s => s.StudentCode)
            .Select(s => new StudentDto(
                s.Id,
                s.StudentCode,
                s.FullName,
                s.Email))
            .ToListAsync(cancellationToken);
    }

    public async Task<SubmissionCreateResult> CreateSubmissionAsync(
        Guid assignmentId,
        CreateSubmissionRequest request,
        CancellationToken cancellationToken = default)
    {
        var errors = ValidateRequest(request);
        if (errors.Count > 0)
        {
            return new SubmissionCreateResult(null, null, errors);
        }

        var assignment = await db.Assignments
            .AsNoTracking()
            .Where(a => a.Id == assignmentId)
            .Select(a => new { a.Id, a.Title })
            .FirstOrDefaultAsync(cancellationToken);

        if (assignment is null)
        {
            return new SubmissionCreateResult(null, $"Assignment '{assignmentId}' was not found.", null);
        }

        var student = await db.Students
            .AsNoTracking()
            .Where(s => s.Id == request.StudentId)
            .Select(s => new { s.Id, s.FullName })
            .FirstOrDefaultAsync(cancellationToken);

        if (student is null)
        {
            return new SubmissionCreateResult(null, $"Student '{request.StudentId}' was not found.", null);
        }

        var submission = new Shared.Contracts.Entities.Submission
        {
            Id = Guid.NewGuid(),
            AssignmentId = assignment.Id,
            StudentId = student.Id,
            Content = request.Content.Trim(),
            SubmittedAt = DateTimeOffset.UtcNow,
            Status = SubmissionStatus.Submitted
        };

        db.Submissions.Add(submission);
        await db.SaveChangesAsync(cancellationToken);

        // Lưu DB thành công trước khi publish để Worker luôn đọc được bản ghi mới nhất.
        var submittedEvent = new SubmissionSubmittedEvent(
            submission.Id,
            submission.AssignmentId,
            submission.StudentId,
            submission.Content,
            submission.SubmittedAt);

        await publisher.PublishSubmissionSubmittedAsync(submittedEvent, cancellationToken);

        logger.LogInformation(
            "Created submission {SubmissionId} for assignment {AssignmentId} and dispatched grading request.",
            submission.Id,
            submission.AssignmentId);

        var response = new SubmissionResponse(
            submission.Id,
            submission.AssignmentId,
            assignment.Title,
            submission.StudentId,
            student.FullName,
            submission.Content,
            submission.SubmittedAt,
            submission.Status,
            submission.Score,
            submission.Feedback,
            submission.GradedAt);

        return new SubmissionCreateResult(response, null, null);
    }

    public async Task<SubmissionResponse?> GetSubmissionByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await db.Submissions
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SubmissionResponse(
                s.Id,
                s.AssignmentId,
                s.Assignment != null ? s.Assignment.Title : null,
                s.StudentId,
                s.Student != null ? s.Student.FullName : null,
                s.Content,
                s.SubmittedAt,
                s.Status,
                s.Score,
                s.Feedback,
                s.GradedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SubmissionResponse>?> GetSubmissionsByStudentAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var studentExists = await db.Students
            .AsNoTracking()
            .AnyAsync(s => s.Id == studentId, cancellationToken);

        if (!studentExists)
        {
            return null;
        }

        return await db.Submissions
            .AsNoTracking()
            .Where(s => s.StudentId == studentId)
            .OrderByDescending(s => s.SubmittedAt)
            .Select(s => new SubmissionResponse(
                s.Id,
                s.AssignmentId,
                s.Assignment != null ? s.Assignment.Title : null,
                s.StudentId,
                s.Student != null ? s.Student.FullName : null,
                s.Content,
                s.SubmittedAt,
                s.Status,
                s.Score,
                s.Feedback,
                s.GradedAt))
            .ToListAsync(cancellationToken);
    }

    private static Dictionary<string, string[]> ValidateRequest(CreateSubmissionRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (request.StudentId == Guid.Empty)
        {
            errors[nameof(request.StudentId)] = ["StudentId must be a non-empty GUID."];
        }

        if (string.IsNullOrWhiteSpace(request.Content))
        {
            errors[nameof(request.Content)] = ["Content must not be empty."];
        }
        else if (request.Content.Trim().Length > MaxContentLength)
        {
            errors[nameof(request.Content)] = [$"Content must not exceed {MaxContentLength} characters."];
        }

        return errors;
    }
}
