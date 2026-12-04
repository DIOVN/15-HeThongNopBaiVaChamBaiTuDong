using System.Text.Json.Serialization;
using Scalar.AspNetCore;
using Shared.Contracts.Messaging;
using Shared.Data;
using Submission.Api.Endpoints;
using Submission.Api.Messaging;
using Submission.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader());
});

builder.Services.Configure<RabbitMqOptions>(
    builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.AddSingleton<ISubmissionEventPublisher, RabbitMqSubmissionEventPublisher>();

builder.Services.AddSharedData(builder.Configuration);
builder.Services.AddScoped<ISubmissionService, SubmissionService>();

var app = builder.Build();

await SeedData.InitializeDatabaseAsync(app.Services);

app.UseExceptionHandler();
app.UseCors();

app.MapOpenApi();
app.MapScalarApiReference(options =>
{
    options.Title = "Đề tài 15 - Submission API";
});

app.MapSubmissionEndpoints();

app.Run();

public partial class Program;
