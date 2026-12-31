using Dispatch.Application.ReceiveOperatorDecision;
using Dispatch.Application.ReceiveRequest;
using Dispatch.Application.SendInstruction;
using Dispatch.Functions.Configuration;
using Dispatch.Functions.Errors;
using Dispatch.Infrastructure.Companies;
using Dispatch.Infrastructure.Database;
using Dispatch.Infrastructure.Workflows;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

FunctionsApplicationBuilder builder = FunctionsApplication.CreateBuilder(args);
DispatchSettings settings = DispatchSettings.Read(builder.Configuration);

// A workflow has its own retries, but a message has none that wait.
builder.UseWhen<MessageRetryMiddleware>(context => context.IsMessage);
builder.UseWhen<ErrorLoggingMiddleware>(context => !context.IsMessage);
builder.Services.AddDispatchDatabase(settings.SqlConnectionString);
builder.Services.AddWorkflowEngine(settings.WorkflowEngineConnectionString);
builder.Services.AddCompanyClient(settings.CompanyApiUrl);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ReceiveRequestHandler>();
builder.Services.AddScoped<SaveDispatchHandler>();
builder.Services.AddScoped<RecordSentInstructionHandler>();
builder.Services.AddScoped<SendInstructionHandler>();
builder.Services.AddScoped<RecordAnswerHandler>();
builder.Services.AddScoped<RecordOperatorDecisionHandler>();

builder.Build().Run();
