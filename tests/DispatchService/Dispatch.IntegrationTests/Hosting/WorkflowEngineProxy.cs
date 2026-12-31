using System.Net;
using System.Net.Sockets;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>
/// Stands between an app and the workflow engine. It can hold back the answers, so that the engine does what the app asks but
/// the app doesn't get to know it. It can also cut the connections, as if the engine is down.
/// </summary>
internal sealed class WorkflowEngineProxy : IAsyncDisposable
{
    private const int EnginePort = 8080;
    private const int BufferSize = 16 * 1024;

    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource stopping = new();
    private readonly Task accepting;
    private volatile bool isHoldingAnswers;
    private volatile CancellationTokenSource connected = new();

    /// <summary>Starts on a free port, and passes everything on until told otherwise.</summary>
    public WorkflowEngineProxy()
    {
        listener.Start();
        ConnectionString = $"Endpoint=http://localhost:{((IPEndPoint)listener.LocalEndpoint).Port};Authentication=None";
        accepting = AcceptConnections();
    }

    /// <summary>The setting that makes an app use this proxy instead of the engine itself.</summary>
    public string ConnectionString { get; }

    /// <summary>From now on the engine still receives everything, but none of its answers arrive.</summary>
    public void HoldAnswers() => isHoldingAnswers = true;

    /// <summary>Ends every connection, and refuses new ones until <see cref="Reconnect"/>.</summary>
    public void Disconnect() => connected.Cancel();

    /// <summary>Lets the app reach the engine again.</summary>
    public void Reconnect() => connected = new CancellationTokenSource();

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await stopping.CancelAsync();
        await connected.CancelAsync();
        listener.Dispose();
        await accepting;
        stopping.Dispose();
    }

    private async Task AcceptConnections()
    {
        var connections = new List<Task>();

        try
        {
            while (true)
            {
                TcpClient app = await listener.AcceptTcpClientAsync(stopping.Token);
                connections.Add(PassOn(app, connected.Token));
            }
        }
        catch (OperationCanceledException)
        {
            await Task.WhenAll(connections);
        }
    }

    private async Task PassOn(TcpClient app, CancellationToken disconnected)
    {
        using TcpClient fromApp = app;
        using var toEngine = new TcpClient();

        try
        {
            await toEngine.ConnectAsync(IPAddress.Loopback, EnginePort, disconnected);

            // Ends, and closes both connections, as soon as one side does.
            await await Task.WhenAny(
                fromApp.GetStream().CopyToAsync(toEngine.GetStream(), disconnected),
                CopyAnswers(toEngine.GetStream(), fromApp.GetStream(), disconnected));
        }
        catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException)
        {
            // Normal here: the test killed the app, cut the connection, or is over.
        }
    }

    private async Task CopyAnswers(NetworkStream engine, NetworkStream app, CancellationToken disconnected)
    {
        byte[] buffer = new byte[BufferSize];
        int length;

        while ((length = await engine.ReadAsync(buffer, disconnected)) > 0)
        {
            if (isHoldingAnswers)
            {
                await Task.Delay(Timeout.Infinite, disconnected);
            }

            await app.WriteAsync(buffer.AsMemory(0, length), disconnected);
        }
    }
}
