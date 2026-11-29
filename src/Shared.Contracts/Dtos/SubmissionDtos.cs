using Shared.Contracts.Enums;

namespace Shared.Contracts.Dtos;

public sealed record StudentDto(
    Guid Id,
    string StudentCode,
    string FullName,
    string Email);

public sealed record AssignmentDto(
    Guid Id,
    string Title,
    string Description,
    decimal MaxScore,
    DateTimeOffset? DueDate,
    DateTimeOffset CreatedAt);

public sealed record CreateSubmissionRequest(
    Guid StudentId,
    string Content);

public sealed record SubmissionResponse(
    Guid Id,
    Guid AssignmentId,
    string? AssignmentTitle,
    Guid StudentId,
    string? StudentName,
    string Content,
    DateTimeOffset SubmittedAt,
    SubmissionStatus Status,
    decimal? Score,
    string? Feedback,
    DateTimeOffset? GradedAt);
