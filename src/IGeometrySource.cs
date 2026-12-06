namespace StreamlineBuilder;

/// <summary>Axis aligned bounding box.</summary>
public readonly record struct Bounds(float[] Min, float[] Max)
{
    public static Bounds Symmetric(float halfExtent) =>
        new([-halfExtent, -halfExtent, -halfExtent], [halfExtent, halfExtent, halfExtent]);
}

/// <summary>
/// Indexed triangle mesh with one normal per vertex.
/// Positions and Normals hold 3 floats per vertex, Indices 3 entries per triangle (counter-clockwise).
/// Coordinates are right-handed, Z up (Blender's convention).
/// </summary>
public sealed record MeshData(float[] Positions, float[] Normals, uint[] Indices, Bounds Bounds)
{
    public int VertexCount => Positions.Length / 3;
    public int TriangleCount => Indices.Length / 3;
}

/// <summary>Produces the geometry for a point in time. Must be thread safe.</summary>
public interface IGeometrySource
{
    MeshData GetMesh(double timeSeconds);

    /// <summary>Cheap outer dimensions used by the plugin's design mode.</summary>
    Bounds GetBounds(double timeSeconds);
}
