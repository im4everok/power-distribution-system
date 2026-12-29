using Microsoft.Extensions.Configuration;

namespace Dispatch.Functions.Configuration;

/// <summary>The settings that the app can't run without.</summary>
internal sealed class DispatchSettings
{
    private const string SqlConnectionStringName = "SqlConnectionString";

    private static readonly string[] RequiredNames =
    [
        "AzureWebJobsStorage",
        "DURABLE_TASK_SCHEDULER_CONNECTION_STRING",
        SqlConnectionStringName,
        "TASKHUB_NAME",
    ];

    private DispatchSettings(string sqlConnectionString)
    {
        SqlConnectionString = sqlConnectionString;
    }

    /// <summary>Says how to reach the database. Contains the password, so never log it.</summary>
    public string SqlConnectionString { get; }

    /// <summary>Reads the settings, and checks that none is missing.</summary>
    /// <exception cref="InvalidOperationException">A required setting is missing. The message names each one.</exception>
    public static DispatchSettings Read(IConfiguration configuration)
    {
        string[] missingNames = RequiredNames.Where(name => string.IsNullOrWhiteSpace(configuration[name])).ToArray();

        if (missingNames.Length > 0)
        {
            throw new InvalidOperationException(
                $"Missing required setting(s): {string.Join(", ", missingNames)}. " +
                "Run ./start.ps1, or fill them in as shown in src/Dispatch.Functions/local.settings.example.json.");
        }

        return new DispatchSettings(configuration[SqlConnectionStringName]!);
    }
}
