using Grading.Worker;
using Grading.Worker.Grading;
using Grading.Worker.Messaging;
using Shared.Contracts.Messaging;
using Shared.Data;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<RabbitMqOptions>(
    builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.Configure<GradingOptions>(
    builder.Configuration.GetSection(GradingOptions.SectionName));

builder.Services.AddSharedData(builder.Configuration);
builder.Services.AddSingleton<IGradingEngine, SimulatedGradingEngine>();
builder.Services.AddSingleton<IGradedEventPublisher, RabbitMqGradedEventPublisher>();
builder.Services.AddScoped<SubmissionGradingProcessor>();
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
