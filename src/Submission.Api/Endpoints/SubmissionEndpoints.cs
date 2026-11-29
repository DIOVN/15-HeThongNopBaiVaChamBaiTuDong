using Shared.Contracts.Dtos;
using Submission.Api.Services;

namespace Submission.Api.Endpoints;

/// <summary>
/// Định nghĩa các REST endpoint tối thiểu cho bài tập, sinh viên và bài nộp.
/// </summary>
public static class SubmissionEndpoints
{
    public static IEndpointRouteBuilder MapSubmissionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "Submission.Api" }))
            .WithTags("Health")
            .WithSummary("Kiểm tra trạng thái dịch vụ");

        app.MapGet("/assignments", async (ISubmissionService service, CancellationToken ct) =>
                Results.Ok(await service.GetAssignmentsAsync(ct)))
            .WithName("GetAssignments")
            .WithTags("Assignments")
            .WithSummary("Tra cứu danh sách bài tập")
            .Produces<IReadOnlyList<AssignmentDto>>(StatusCodes.Status200OK);

        app.MapGet("/students", async (ISubmissionService service, CancellationToken ct) =>
                Results.Ok(await service.GetStudentsAsync(ct)))
            .WithName("GetStudents")
            .WithTags("Students")
            .WithSummary("Tra cứu danh sách sinh viên mẫu")
            .Produces<IReadOnlyList<StudentDto>>(StatusCodes.Status200OK);

        app.MapPost("/assignments/{id:guid}/submissions", async (
                Guid id,
                CreateSubmissionRequest request,
                ISubmissionService service,
                CancellationToken ct) =>
            {
                var result = await service.CreateSubmissionAsync(id, request, ct);

                if (result.IsValidationError)
                {
                    return Results.ValidationProblem(result.ValidationErrors!);
                }

                if (result.IsNotFound)
                {
                    return Results.Problem(
                        title: "Resource not found",
                        detail: result.NotFoundMessage,
                        statusCode: StatusCodes.Status404NotFound);
                }

                return Results.CreatedAtRoute(
                    "GetSubmissionById",
                    new { id = result.Submission!.Id },
                    result.Submission);
            })
            .WithName("CreateSubmission")
            .WithTags("Submissions")
            .WithSummary("Nộp bài cho một bài tập và tạo trạng thái Submitted")
            .Produces<SubmissionResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/submissions/{id:guid}", async (Guid id, ISubmissionService service, CancellationToken ct) =>
            {
                var submission = await service.GetSubmissionByIdAsync(id, ct);
                return submission is null
                    ? Results.Problem(
                        title: "Resource not found",
                        detail: $"Submission '{id}' was not found.",
                        statusCode: StatusCodes.Status404NotFound)
                    : Results.Ok(submission);
            })
            .WithName("GetSubmissionById")
            .WithTags("Submissions")
            .WithSummary("Tra cứu chi tiết trạng thái và kết quả bài nộp")
            .Produces<SubmissionResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/students/{studentId:guid}/submissions", async (
                Guid studentId,
                ISubmissionService service,
                CancellationToken ct) =>
            {
                var submissions = await service.GetSubmissionsByStudentAsync(studentId, ct);
                return submissions is null
                    ? Results.Problem(
                        title: "Resource not found",
                        detail: $"Student '{studentId}' was not found.",
                        statusCode: StatusCodes.Status404NotFound)
                    : Results.Ok(submissions);
            })
            .WithName("GetStudentSubmissions")
            .WithTags("Students")
            .WithSummary("Tra cứu danh sách bài nộp của một sinh viên")
            .Produces<IReadOnlyList<SubmissionResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
