namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The whole service: the API and the app that runs the workflows, each in its own process.</summary>
internal sealed class DispatchService : IAsyncDisposable
{
    private readonly ApiApp api;

    private DispatchService(ApiApp api, FunctionsApp workflows)
    {
        this.api = api;
        Workflows = workflows;
    }

    /// <summary>The setting that points at a database address where nothing listens.</summary>
    public static IReadOnlyDictionary<string, string> UnreachableDatabase { get; } = new Dictionary<string, string>
    {
        ["SqlConnectionString"] = "Server=127.0.0.1,1;Database=Dispatch;User ID=sa;Password=wrong;Connect Timeout=3",
    };

    /// <summary>Calls the API.</summary>
    public HttpClient Client => api.Client;

    /// <summary>The app that runs the workflows.</summary>
    public FunctionsApp Workflows { get; }

    /// <summary>Starts both apps so that they send instructions to this company, and waits until they are ready.</summary>
    public static Task<DispatchService> StartWithCompany(
        string taskHub, Uri companyApiUrl, CancellationToken cancellationToken) =>
        Start(CreateSettings(taskHub, companyApiUrl), cancellationToken);

    /// <summary>Starts both apps with a database address where nothing listens, and waits until they are ready.</summary>
    public static Task<DispatchService> StartWithoutDatabase(string taskHub, CancellationToken cancellationToken)
    {
        Dictionary<string, string> settings = CreateSettings(taskHub);
        foreach ((string name, string value) in UnreachableDatabase)
        {
            settings[name] = value;
        }

        return Start(settings, cancellationToken);
    }

    /// <summary>
    /// The settings for a service with a task hub and a queue of its own, so that it doesn't take the work of another one.
    /// </summary>
    public static Dictionary<string, string> CreateSettings(string taskHub, Uri? companyApiUrl = null)
    {
        var settings = new Dictionary<string, string>
        {
            ["TASKHUB_NAME"] = taskHub,
            ["ChangeLoadQueueName"] = RequestQueue.GetName(taskHub),
        };

        if (companyApiUrl is not null)
        {
            settings["CompanyApiUrl"] = companyApiUrl.ToString();
        }

        return settings;
    }

    /// <summary>Kills both apps, together with the processes that they started.</summary>
    public async ValueTask DisposeAsync()
    {
        await Workflows.DisposeAsync();
        await api.DisposeAsync();
    }

    private static async Task<DispatchService> Start(
        Dictionary<string, string> settings, CancellationToken cancellationToken)
    {
        Task<FunctionsApp> startingWorkflows = FunctionsApp.Start(settings, cancellationToken);
        ApiApp api;

        try
        {
            api = await ApiApp.Start(settings, cancellationToken);
        }
        catch
        {
            await (await startingWorkflows).DisposeAsync();
            throw;
        }

        try
        {
            return new DispatchService(api, await startingWorkflows);
        }
        catch
        {
            await api.DisposeAsync();
            throw;
        }
    }
}
