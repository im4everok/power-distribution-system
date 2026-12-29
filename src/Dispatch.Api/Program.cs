using Dispatch.Api.Configuration;
using Dispatch.Api.Dispatches;
using Dispatch.Api.Errors;
using Dispatch.Api.Health;
using Dispatch.Api.Ping;
using Dispatch.Infrastructure.Database;
using Microsoft.DurableTask.Client;
using Microsoft.DurableTask.Client.AzureManaged;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
ApiSettings settings = ApiSettings.Read(builder.Configuration);

builder.Services.AddDispatchDatabase(settings.SqlConnectionString);
builder.Services.AddDurableTaskClient(
    workflows => workflows.UseDurableTaskScheduler(settings.WorkflowEngineConnectionString));
builder.Services.AddScoped<DatabaseConnectionCheck>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddExceptionHandler<UnexpectedErrorHandler>();

WebApplication app = builder.Build();

app.UseExceptionHandler(_ => { }); // UnexpectedErrorHandler does the work, but this method needs an argument.
app.MapDispatchEndpoints();
app.MapHealthEndpoint();
app.MapPingEndpoints();

app.Run();
