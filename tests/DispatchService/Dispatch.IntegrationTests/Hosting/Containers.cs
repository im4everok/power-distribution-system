using System.Net.Sockets;

namespace Dispatch.IntegrationTests.Hosting;

/// <summary>The containers that these tests need.</summary>
internal static class Containers
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(3);

    private static readonly (string Name, int Port)[] Required =
    [
        ("SQL Server", 1433),
        ("Durable Task Scheduler emulator", 8080),
        ("Azurite", 10000),
        ("Service Bus emulator", 5672),
    ];

    /// <summary>Fails with a message that says what to start, when a container can't be reached.</summary>
    public static async Task EnsureRunning(CancellationToken cancellationToken)
    {
        foreach ((string name, int port) in Required)
        {
            if (!await CanConnect(port, cancellationToken))
            {
                throw new InvalidOperationException(
                    $"{name} doesn't answer on port {port}. Start Docker, run ./start.ps1 and try again.");
            }
        }
    }

    private static async Task<bool> CanConnect(int port, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ConnectTimeout);

        try
        {
            await client.ConnectAsync("127.0.0.1", port, timeout.Token);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
