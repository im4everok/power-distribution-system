using Dispatch.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace Dispatch.Functions.Configuration;

/// <summary>The settings that the workflows can't run without.</summary>
internal sealed class DispatchSettings
{
    private const string SqlConnectionStringName = "SqlConnectionString";
    private const string CompanyApiUrlName = "CompanyApiUrl";
    private const string SchedulerConnectionStringName = "DURABLE_TASK_SCHEDULER_CONNECTION_STRING";
    private const string TaskHubName = "TASKHUB_NAME";

    private static readonly string[] RequiredNames =
    [
        "AzureWebJobsStorage",
        "ChangeLoadQueueName",
        CompanyApiUrlName,
        SchedulerConnectionStringName,
        "ServiceBusConnectionString",
        SqlConnectionStringName,
        TaskHubName,
    ];

    private DispatchSettings(string sqlConnectionString, string workflowEngineConnectionString, Uri companyApiUrl)
    {
        SqlConnectionString = sqlConnectionString;
        WorkflowEngineConnectionString = workflowEngineConnectionString;
        CompanyApiUrl = companyApiUrl;
    }

    /// <summary>Says how to reach the database. Contains the password, so never log it.</summary>
    public string SqlConnectionString { get; }

    /// <summary>Says how to reach the workflow engine, and which workflows are ours: those in the same task hub.</summary>
    public string WorkflowEngineConnectionString { get; }

    /// <summary>The address of the company's API.</summary>
    public Uri CompanyApiUrl { get; }

    /// <summary>Reads the settings, and checks that none is missing.</summary>
    /// <exception cref="InvalidOperationException">A required setting is missing or unusable. The message names it.</exception>
    public static DispatchSettings Read(IConfiguration configuration)
    {
        RequiredSettings.Check(
            configuration, RequiredNames, "src/DispatchService/Dispatch.Functions/local.settings.example.json");

        if (!Uri.TryCreate(configuration[CompanyApiUrlName], UriKind.Absolute, out Uri? companyApiUrl)
            || (companyApiUrl.Scheme != Uri.UriSchemeHttp && companyApiUrl.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"The setting {CompanyApiUrlName} must be a full address, such as http://localhost:7080.");
        }

        return new DispatchSettings(
            configuration[SqlConnectionStringName]!,
            $"{configuration[SchedulerConnectionStringName]};TaskHub={configuration[TaskHubName]}",
            companyApiUrl);
    }
}
