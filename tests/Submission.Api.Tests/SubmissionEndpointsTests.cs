using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Shared.Contracts.Dtos;
using Shared.Contracts.Enums;
using Shared.Data;

namespace Submission.Api.Tests;

public sealed class SubmissionEndpointsTests
{
    [Fact]
    public async Task GetAssignments_ReturnsSeededAssignments()
    {
        using var factory = new SubmissionApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/assignments");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var assignments = await response.Content.ReadFromJsonAsync<List<AssignmentDto>>(factory.JsonOptions);
        Assert.NotNull(assignments);
        Assert.Equal(SeedData.DefaultAssignments.Count, assignments.Count);
        Assert.Equal(SeedData.DefaultAssignments[0].Id, assignments[0].Id);
    }

    [Fact]
    public async Task GetStudents_ReturnsSeededStudents()
    {
        using var factory = new SubmissionApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/students");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var students = await response.Content.ReadFromJsonAsync<List<StudentDto>>(factory.JsonOptions);
        Assert.NotNull(students);
        Assert.Equal(SeedData.DefaultStudents.Count, students.Count);
    }

    [Fact]
    public async Task CreateSubmission_WithValidPayload_ReturnsCreatedAndPersistsSubmittedStatus()
    {
        using var factory = new SubmissionApiFactory();
        using var client = factory.CreateClient();

        var assignment = SeedData.DefaultAssignments[0];
        var student = SeedData.DefaultStudents[0];
        var request = new CreateSubmissionRequest(
            student.Id,
            "  RabbitMQ sử dụng exchange và routing key để đưa message vào queue, sau đó consumer gửi ack.  ");

        var createResponse = await client.PostAsJsonAsync($"/assignments/{assignment.Id}/submissions", request);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.NotNull(createResponse.Headers.Location);

        var created = await createResponse.Content.ReadFromJsonAsync<SubmissionResponse>(factory.JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(SubmissionStatus.Submitted, created.Status);
        Assert.Equal(assignment.Id, created.AssignmentId);
        Assert.Equal(assignment.Title, created.AssignmentTitle);
        Assert.Equal(student.Id, created.StudentId);
        Assert.Equal(student.FullName, created.StudentName);
        Assert.Equal(request.Content.Trim(), created.Content);
        Assert.Null(created.Score);
        Assert.Null(created.GradedAt);

        var getResponse = await client.GetAsync($"/submissions/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var fetched = await getResponse.Content.ReadFromJsonAsync<SubmissionResponse>(factory.JsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched.Id);
        Assert.Equal(SubmissionStatus.Submitted, fetched.Status);

        Assert.Single(factory.EventPublisher.PublishedEvents);
        Assert.True(factory.EventPublisher.PublishedEvents.TryDequeue(out var published));
        Assert.Equal(created.Id, published.SubmissionId);
        Assert.Equal(assignment.Id, published.AssignmentId);
        Assert.Equal(student.Id, published.StudentId);
        Assert.Equal(request.Content.Trim(), published.Content);
    }

    [Fact]
    public async Task CreateSubmission_WithEmptyContent_ReturnsBadRequestValidationProblem()
    {
        using var factory = new SubmissionApiFactory();
        using var client = factory.CreateClient();

        var assignmentId = SeedData.DefaultAssignments[0].Id;
        var studentId = SeedData.DefaultStudents[0].Id;

        var response = await client.PostAsJsonAsync(
            $"/assignments/{assignmentId}/submissions",
            new CreateSubmissionRequest(studentId, "   "));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(factory.JsonOptions);
        Assert.NotNull(problem);
        Assert.True(problem.Errors.ContainsKey(nameof(CreateSubmissionRequest.Content)));
        Assert.Empty(factory.EventPublisher.PublishedEvents);
    }

    [Fact]
    public async Task CreateSubmission_WithEmptyStudentId_ReturnsBadRequestValidationProblem()
    {
        using var factory = new SubmissionApiFactory();
        using var client = factory.CreateClient();

        var assignmentId = SeedData.DefaultAssignments[0].Id;

        var response = await client.PostAsJsonAsync(
            $"/assignments/{assignmentId}/submissions",
            new CreateSubmissionRequest(Guid.Empty, "Nội dung bài làm hợp lệ"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(factory.JsonOptions);
        Assert.NotNull(problem);
        Assert.True(problem.Errors.ContainsKey(nameof(CreateSubmissionRequest.StudentId)));
    }

    [Fact]
    public async Task CreateSubmission_WhenAssignmentDoesNotExist_ReturnsNotFound()
    {
        using var factory = new SubmissionApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            $"/assignments/{Guid.NewGuid()}/submissions",
            new CreateSubmissionRequest(SeedData.DefaultStudents[0].Id, "Nội dung bài làm"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateSubmission_WhenStudentDoesNotExist_ReturnsNotFound()
    {
        using var factory = new SubmissionApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            $"/assignments/{SeedData.DefaultAssignments[0].Id}/submissions",
            new CreateSubmissionRequest(Guid.NewGuid(), "Nội dung bài làm"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetSubmissionById_WhenNotFound_ReturnsNotFound()
    {
        using var factory = new SubmissionApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/submissions/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetStudentSubmissions_ReturnsSubmissionsOrderedNewestFirst()
    {
        using var factory = new SubmissionApiFactory();
        using var client = factory.CreateClient();

        var studentId = SeedData.DefaultStudents[1].Id;
        var firstAssignmentId = SeedData.DefaultAssignments[0].Id;
        var secondAssignmentId = SeedData.DefaultAssignments[1].Id;

        var firstResponse = await client.PostAsJsonAsync(
            $"/assignments/{firstAssignmentId}/submissions",
            new CreateSubmissionRequest(studentId, "Bài nộp đầu tiên"));
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        await Task.Delay(15);

        var secondResponse = await client.PostAsJsonAsync(
            $"/assignments/{secondAssignmentId}/submissions",
            new CreateSubmissionRequest(studentId, "Bài nộp thứ hai"));
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);

        var listResponse = await client.GetAsync($"/students/{studentId}/submissions");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var submissions = await listResponse.Content.ReadFromJsonAsync<List<SubmissionResponse>>(factory.JsonOptions);
        Assert.NotNull(submissions);
        Assert.Equal(2, submissions.Count);
        Assert.Equal("Bài nộp thứ hai", submissions[0].Content);
        Assert.Equal("Bài nộp đầu tiên", submissions[1].Content);
    }

    [Fact]
    public async Task GetStudentSubmissions_WhenStudentDoesNotExist_ReturnsNotFound()
    {
        using var factory = new SubmissionApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/students/{Guid.NewGuid()}/submissions");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
