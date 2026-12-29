using Dispatch.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace Dispatch.Functions.Configuration;

/// <summary>The settings that the workflows can't run without.</summary>
internal sealed class DispatchSettings
{
    private const string SqlConnectionStringName = "SqlConnectionString";
    private const string CompanyApiUrlName = "CompanyApiUrl";

    private static readonly string[] RequiredNames =
    [
        "AzureWebJobsStorage",
        CompanyApiUrlName,
        "DURABLE_TASK_SCHEDULER_CONNECTION_STRING",
        SqlConnectionStringName,
        "TASKHUB_NAME",
    ];

    private DispatchSettings(string sqlConnectionString, Uri companyApiUrl)
    {
        SqlConnectionString = sqlConnectionString;
        CompanyApiUrl = companyApiUrl;
    }

    /// <summary>Says how to reach the database. Contains the password, so never log it.</summary>
    public string SqlConnectionString { get; }

    /// <summary>The address of the company's API.</summary>
    public Uri CompanyApiUrl { get; }

    /// <summary>Reads the settings, and checks that none is missing.</summary>
    /// <exception cref="InvalidOperationException">A required setting is missing or unusable. The message names it.</exception>
    public static DispatchSettings Read(IConfiguration configuration)
    {
        RequiredSettings.Check(configuration, RequiredNames, "src/DispatchService/Dispatch.Functions/local.settings.example.json");

        if (!Uri.TryCreate(configuration[CompanyApiUrlName], UriKind.Absolute, out Uri? companyApiUrl)
            || (companyApiUrl.Scheme != Uri.UriSchemeHttp && companyApiUrl.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                $"The setting {CompanyApiUrlName} must be a full address, such as http://localhost:7080.");
        }

        return new DispatchSettings(configuration[SqlConnectionStringName]!, companyApiUrl);
    }
}
