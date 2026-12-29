using System.Net;

namespace Akinci.Infrastructure.IntegrationTests;

/// <summary>Her isteği verilen işleyiciye aktaran yerel HTTP sunucusu.</summary>
internal sealed class LocalTestServer : IDisposable
{
    private readonly HttpListener _listener = new();

    public string Url { get; }

    public LocalTestServer(Func<HttpListenerContext, Task> handler)
    {
        using var socket = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        Url = $"http://127.0.0.1:{((IPEndPoint)socket.LocalEndpoint).Port}/";
        socket.Stop();

        _listener.Prefixes.Add(Url);
        _listener.Start();
        _ = Task.Run(async () =>
        {
            while (_listener.IsListening)
            {
                HttpListenerContext context;
                try { context = await _listener.GetContextAsync(); }
                catch { return; }
                _ = Task.Run(async () =>
                {
                    try { await handler(context); context.Response.Close(); }
                    catch { try { context.Response.Abort(); } catch { } }
                });
            }
        });
    }

    public void Dispose() => _listener.Close();
}
