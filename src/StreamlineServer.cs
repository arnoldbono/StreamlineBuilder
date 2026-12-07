using System.Net;
using System.Net.Sockets;
using System.Collections.Concurrent;
using System.Text;

namespace StreamlineBuilder;

/// <summary>TCP server bound to the loopback interface only.</summary>
public sealed class StreamlineServer(IGeometrySource source, int port, bool verbose)
{
    private readonly ConcurrentDictionary<string, double[]> _seeds = new(StringComparer.Ordinal);
    private static readonly UTF8Encoding Utf8 = new(false, true);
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

                if (!Protocol.TryParseRequest(buffer, out var request))
                {
                    Protocol.WriteHeader(stream, Protocol.Status.BadRequest, request.Type, 0, 0, Bounds.Symmetric(0));
                    break; // the stream may be out of sync; drop the client
                }
                if (request.Version != Protocol.Version)
                {
                    Protocol.WriteHeader(stream, Protocol.Status.Unsupported, request.Type, 0, 0, Bounds.Symmetric(0));
                    break;
                }
                var nameBytes = new byte[request.NameLength];
                if (!TryReadRequest(stream, nameBytes)) break;
                var name = Utf8.GetString(nameBytes);
                if (name.Contains('\0'))
                {
                    Protocol.WriteHeader(stream, Protocol.Status.BadRequest, request.Type, 0, 0, Bounds.Symmetric(0));
                    break;
                }
                if (!_seeds.TryGetValue(name, out var seed))
                {
                    if (request.Flags != 1 || request.Seed.Any(x => !double.IsFinite(x)))
                    {
                        Protocol.WriteHeader(stream, Protocol.Status.BadRequest, request.Type, 0, 0, Bounds.Symmetric(0));
                        continue;
                    }
                    seed = _seeds.GetOrAdd(name, request.Seed);
                }
                Respond(stream, request, seed);
            }
        }
        catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException or DecoderFallbackException)
        {
            // Client went away or we are shutting down.
        }
        finally
        {
            client.Dispose();
            Console.WriteLine("Plugin disconnected");
        }
    }

    private void Respond(Stream stream, Protocol.Request request, double[] seed)
    {
        switch ((Protocol.RequestType)request.Type)
        {
            case Protocol.RequestType.Bounds:
                var bounds = Translate(source.GetBounds(request.Time, request.StepSize, request.Steps), seed);
                Protocol.WriteHeader(stream, Protocol.Status.Ok, request.Type, 0, 0, bounds);
                break;
            case Protocol.RequestType.Geometry:
                var mesh = source.GetMesh(request.Time, request.StepSize, request.Steps);
                var positions = (float[])mesh.Positions.Clone();
                for (var i = 0; i < positions.Length; i++) positions[i] += (float)seed[i % 3];
                mesh = mesh with { Positions = positions, Bounds = Translate(mesh.Bounds, seed) };
                Protocol.WriteHeader(stream, Protocol.Status.Ok, request.Type, mesh.VertexCount, mesh.TriangleCount, mesh.Bounds);
                Protocol.WriteMesh(stream, mesh);
                break;
            default:
                Protocol.WriteHeader(stream, Protocol.Status.Unsupported, request.Type, 0, 0, Bounds.Symmetric(0));
                return;
        }

        if (verbose) Console.WriteLine($"{(Protocol.RequestType)request.Type} t={request.Time:F3}s");
    }

    private static Bounds Translate(Bounds bounds, double[] seed) =>
        new(bounds.Min.Select((value, i) => value + (float)seed[i]).ToArray(),
            bounds.Max.Select((value, i) => value + (float)seed[i]).ToArray());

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
