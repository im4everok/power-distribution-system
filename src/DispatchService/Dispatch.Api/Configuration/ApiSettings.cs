using Dispatch.Infrastructure.Configuration;

namespace Dispatch.Api.Configuration;

/// <summary>The settings that the API can't run without.</summary>
internal sealed class ApiSettings
{
    private const string SqlConnectionStringName = "SqlConnectionString";
    private const string SchedulerConnectionStringName = "DURABLE_TASK_SCHEDULER_CONNECTION_STRING";
    private const string TaskHubName = "TASKHUB_NAME";

    private ApiSettings(string sqlConnectionString, string workflowEngineConnectionString)
    {
        SqlConnectionString = sqlConnectionString;
        WorkflowEngineConnectionString = workflowEngineConnectionString;
    }

    /// <summary>Says how to reach the database. Contains the password, so never log it.</summary>
    public string SqlConnectionString { get; }

    /// <summary>Says how to reach the workflow engine, and which workflows are ours: those in the same task hub.</summary>
    public string WorkflowEngineConnectionString { get; }

    /// <summary>Reads the settings, and checks that none is missing.</summary>
    /// <exception cref="InvalidOperationException">A required setting is missing. The message names it.</exception>
    public static ApiSettings Read(IConfiguration configuration)
    {
        RequiredSettings.Check(
            configuration,
            [SchedulerConnectionStringName, SqlConnectionStringName, TaskHubName],
            "src/DispatchService/Dispatch.Api/appsettings.Development.example.json");

        return new ApiSettings(
            configuration[SqlConnectionStringName]!,
            $"{configuration[SchedulerConnectionStringName]};TaskHub={configuration[TaskHubName]}");
    }
}
