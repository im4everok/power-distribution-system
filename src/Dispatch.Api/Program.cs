using Dispatch.Api.Configuration;
using Dispatch.Api.Errors;
using Dispatch.Api.GetDispatch;
using Dispatch.Api.Health;
using Dispatch.Api.ReceiveRequest;
using Dispatch.Api.SettleInstruction;
using Dispatch.Application.GetDispatch;
using Dispatch.Application.ReceiveRequest;
using Dispatch.Application.SettleInstruction;
using Dispatch.Infrastructure.Database;
using Dispatch.Infrastructure.Workflows;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
ApiSettings settings = ApiSettings.Read(builder.Configuration);

builder.Services.AddDispatchDatabase(settings.SqlConnectionString);
builder.Services.AddWorkflowEngine(settings.WorkflowEngineConnectionString);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ReceiveRequestHandler>();
builder.Services.AddScoped<GetDispatchHandler>();
builder.Services.AddScoped<SettleInstructionHandler>();
builder.Services.AddExceptionHandler<UnexpectedErrorHandler>();

WebApplication app = builder.Build();

app.UseExceptionHandler(_ => { }); // UnexpectedErrorHandler does the work, but this method needs an argument.
app.MapReceiveRequestEndpoint();
app.MapGetDispatchEndpoint();
app.MapSettleInstructionEndpoint();
app.MapHealthEndpoint();

app.Run();
