using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace StreamlineBuilder;

/// <summary>Wire protocol shared with StreamlinePlugin. See docs/PROTOCOL.md.</summary>
public static class Protocol
{
    public const uint Version = 3;
    public const uint RequestMagic = 0x51524C53;  // bytes "SLRQ"
    public const uint ResponseMagic = 0x53524C53; // bytes "SLRS"

    public const int RequestSize = 68;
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

    public readonly record struct Request(
        uint Version,
        uint Type,
        double Time,
        uint NameLength,
        uint Flags,
        double[] Seed,
        double StepSize,
        int Steps);

    public static bool TryParseRequest(ReadOnlySpan<byte> buffer, out Request request)
    {
        request = default;
        if (buffer.Length != RequestSize) return false;

        var magic = BinaryPrimitives.ReadUInt32LittleEndian(buffer[..4]);
        var steps = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(64, 4));
        request = new Request(
            BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(4, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(8, 4)),
            ReadDouble(buffer.Slice(16, 8)),
            BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(24, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(28, 4)),
            [ReadDouble(buffer.Slice(32, 8)), ReadDouble(buffer.Slice(40, 8)),
             ReadDouble(buffer.Slice(48, 8))],
            ReadDouble(buffer.Slice(56, 8)),
            steps <= int.MaxValue ? (int)steps : 0);
        return magic == RequestMagic && BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(12, 4)) == 0 &&
            request.NameLength is > 0 and <= 1024 && request.Flags <= 1 &&
            double.IsFinite(request.Time) && request.Seed.All(double.IsFinite) &&
            (request.Flags != 0 || request.Seed.All(value => value == 0)) &&
            double.IsFinite(request.StepSize) && request.StepSize != 0 &&
            steps is > 0 and <= int.MaxValue;
    }

    public static void WriteHeader(Stream stream, Status status, uint type, int vertexCount, int triangleCount, Bounds bounds)
    {
        Span<byte> header = stackalloc byte[ResponseHeaderSize];
        BinaryPrimitives.WriteUInt32LittleEndian(header[..4], ResponseMagic);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(4, 4), Version);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(8, 4), (uint)status);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(12, 4), type);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(16, 4), (uint)vertexCount);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(20, 4), (uint)triangleCount);
        for (var i = 0; i < 3; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(header.Slice(24 + i * 4, 4), BitConverter.SingleToInt32Bits(bounds.Min[i]));
            BinaryPrimitives.WriteInt32LittleEndian(header.Slice(36 + i * 4, 4), BitConverter.SingleToInt32Bits(bounds.Max[i]));
        }
        stream.Write(header);
    }

    private static double ReadDouble(ReadOnlySpan<byte> bytes) =>
        BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(bytes));

    /// <summary>Writes a mesh payload: positions, normals, then indices (all little-endian).</summary>
    public static void WriteMesh(Stream stream, MeshData mesh)
    {
        stream.Write(MemoryMarshal.AsBytes(mesh.Positions.AsSpan()));
        stream.Write(MemoryMarshal.AsBytes(mesh.Normals.AsSpan()));
        stream.Write(MemoryMarshal.AsBytes(mesh.Indices.AsSpan()));
    }
}
