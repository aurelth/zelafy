using System.Net;
using System.Net.Sockets;

namespace Zelafy.IntegrationTests.Persistence;

/// <summary>
/// Um "banco" que aceita a conexão e nunca responde, como um servidor travado ou uma rede que perdeu os pacotes.
/// O sistema operacional completa a conexão TCP sozinho; quem fala com ele espera para sempre.
/// </summary>
internal sealed class SilentServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    public SilentServer() => _listener.Start();

    public string ConnectionString
        => $"Host=127.0.0.1;Port={((IPEndPoint)_listener.LocalEndpoint).Port};Database=zelafy;Username=app;Password={PersistenceHost.UnreachablePassword}";

    public void Dispose() => _listener.Stop();
}
