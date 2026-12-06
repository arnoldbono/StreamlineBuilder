using System.Net;
using System.Net.Sockets;

namespace StreamlineBuilder;

/// <summary>TCP server bound to the loopback interface only.</summary>
public sealed class StreamlineServer(IGeometrySource source, int port, bool verbose)
{
    public async Task RunAsync(CancellationToken cancellation)
    {
        var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        Console.WriteLine($"StreamlineBuilder listening on 127.0.0.1:{port} (Ctrl+C to stop)");

        using var registration = cancellation.Register(listener.Stop);
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(cancellation);
                _ = Task.Run(() => HandleClient(client, cancellation), cancellation);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or SocketException)
        {
            // Normal shutdown.
        }
    }

    private void HandleClient(TcpClient client, CancellationToken cancellation)
    {
        Console.WriteLine($"Plugin connected from {client.Client.RemoteEndPoint}");
        client.NoDelay = true;
        using var registration = cancellation.Register(client.Close);
        try
        {
            using var stream = client.GetStream();
            var buffer = new byte[Protocol.RequestSize];
            while (true)
            {
                if (!TryReadRequest(stream, buffer)) break;

                if (!Protocol.TryParseRequest(buffer, out var request) || request.Version != Protocol.Version)
                {
                    Protocol.WriteHeader(stream, Protocol.Status.BadRequest, request.Type, 0, 0, Bounds.Symmetric(0));
                    break; // the stream may be out of sync; drop the client
                }
                Respond(stream, request);
            }
        }
        catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException)
        {
            // Client went away or we are shutting down.
        }
        finally
        {
            client.Dispose();
            Console.WriteLine("Plugin disconnected");
        }
    }

    private void Respond(Stream stream, Protocol.Request request)
    {
        switch ((Protocol.RequestType)request.Type)
        {
            case Protocol.RequestType.Bounds:
                var bounds = source.GetBounds(request.Time);
                Protocol.WriteHeader(stream, Protocol.Status.Ok, request.Type, 0, 0, bounds);
                break;
            case Protocol.RequestType.Geometry:
                var mesh = source.GetMesh(request.Time);
                Protocol.WriteHeader(stream, Protocol.Status.Ok, request.Type, mesh.VertexCount, mesh.TriangleCount, mesh.Bounds);
                Protocol.WriteMesh(stream, mesh);
                break;
            default:
                Protocol.WriteHeader(stream, Protocol.Status.Unsupported, request.Type, 0, 0, Bounds.Symmetric(0));
                return;
        }
        if (verbose) Console.WriteLine($"{(Protocol.RequestType)request.Type} t={request.Time:F3}s");
    }

    /// <summary>Reads one full request; returns false when the peer closed the connection.</summary>
    private static bool TryReadRequest(Stream stream, byte[] buffer)
    {
        var read = 0;
        while (read < buffer.Length)
        {
            var n = stream.Read(buffer, read, buffer.Length - read);
            if (n == 0) return false;
            read += n;
        }
        return true;
    }
}
