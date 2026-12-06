using System.Runtime.InteropServices;

namespace StreamlineBuilder;

/// <summary>Wire protocol shared with StreamlinePlugin. See docs/PROTOCOL.md.</summary>
public static class Protocol
{
    public const uint Version = 1;
    public const uint RequestMagic = 0x51524C53;  // bytes "SLRQ"
    public const uint ResponseMagic = 0x53524C53; // bytes "SLRS"

    public const int RequestSize = 24;
    public const int ResponseHeaderSize = 48;

    public enum RequestType : uint
    {
        Geometry = 1,
        Bounds = 2,
    }

    public enum Status : uint
    {
        Ok = 0,
        BadRequest = 1,
        Unsupported = 2,
        InternalError = 3,
    }

    public readonly record struct Request(uint Version, uint Type, double Time);

    public static bool TryParseRequest(ReadOnlySpan<byte> buffer, out Request request)
    {
        var magic = BitConverter.ToUInt32(buffer[..4]);
        request = new Request(
            BitConverter.ToUInt32(buffer.Slice(4, 4)),
            BitConverter.ToUInt32(buffer.Slice(8, 4)),
            BitConverter.ToDouble(buffer.Slice(16, 8)));
        return magic == RequestMagic;
    }

    public static void WriteHeader(Stream stream, Status status, uint type, int vertexCount, int triangleCount, Bounds bounds)
    {
        Span<byte> header = stackalloc byte[ResponseHeaderSize];
        BitConverter.TryWriteBytes(header[..4], ResponseMagic);
        BitConverter.TryWriteBytes(header.Slice(4, 4), Version);
        BitConverter.TryWriteBytes(header.Slice(8, 4), (uint)status);
        BitConverter.TryWriteBytes(header.Slice(12, 4), type);
        BitConverter.TryWriteBytes(header.Slice(16, 4), (uint)vertexCount);
        BitConverter.TryWriteBytes(header.Slice(20, 4), (uint)triangleCount);
        for (var i = 0; i < 3; i++)
        {
            BitConverter.TryWriteBytes(header.Slice(24 + i * 4, 4), bounds.Min[i]);
            BitConverter.TryWriteBytes(header.Slice(36 + i * 4, 4), bounds.Max[i]);
        }
        stream.Write(header);
    }

    /// <summary>Writes a mesh payload: positions, normals, then indices (all little-endian).</summary>
    public static void WriteMesh(Stream stream, MeshData mesh)
    {
        stream.Write(MemoryMarshal.AsBytes(mesh.Positions.AsSpan()));
        stream.Write(MemoryMarshal.AsBytes(mesh.Normals.AsSpan()));
        stream.Write(MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
    }
}
