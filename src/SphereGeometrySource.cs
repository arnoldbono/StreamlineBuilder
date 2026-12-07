namespace StreamlineBuilder;

/// <summary>Test geometry: a UV sphere whose radius grows linearly over a duration.</summary>
public sealed class SphereGeometrySource : IGeometrySource
{
    private readonly float[] _directions; // unit vectors, 3 floats per vertex
    private readonly uint[] _indices;
    private readonly double _minRadius;
    private readonly double _maxRadius;
    private readonly double _durationSeconds;

    public SphereGeometrySource(int segments = 64, int rings = 32, double minRadius = 1, double maxRadius = 10, double durationSeconds = 60)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(segments, 3);
        ArgumentOutOfRangeException.ThrowIfLessThan(rings, 2);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(durationSeconds, 0);
        _minRadius = minRadius;
        _maxRadius = maxRadius;
        _durationSeconds = durationSeconds;
        (_directions, _indices) = BuildUnitSphere(segments, rings);
    }

    public double RadiusAt(double timeSeconds)
    {
        var t = double.IsFinite(timeSeconds) ? Math.Clamp(timeSeconds / _durationSeconds, 0, 1) : 0;
        return _minRadius + (_maxRadius - _minRadius) * t;
    }

    public Bounds GetBounds(double timeSeconds, double integrationStepSize, int maxIntegrationSteps) =>
        Bounds.Symmetric((float)RadiusAt(timeSeconds));

    public MeshData GetMesh(double timeSeconds, double integrationStepSize, int maxIntegrationSteps)
    {
        var radius = (float)RadiusAt(timeSeconds);
        var positions = new float[_directions.Length];
        for (var i = 0; i < positions.Length; i++)
            positions[i] = _directions[i] * radius;

        // Unit directions double as the normals; they are shared, never modified.
        return new MeshData(positions, _directions, _indices, Bounds.Symmetric(radius));
    }

    private static (float[] Directions, uint[] Indices) BuildUnitSphere(int segments, int rings)
    {
        var stride = segments + 1; // the seam column is duplicated
        var directions = new float[(rings + 1) * stride * 3];
        for (var i = 0; i <= rings; i++)
        {
            var theta = Math.PI * i / rings; // 0 at the +Z pole
            var (sinT, cosT) = Math.SinCos(theta);
            for (var j = 0; j <= segments; j++)
            {
                var (sinP, cosP) = Math.SinCos(2 * Math.PI * j / segments);
                var v = (i * stride + j) * 3;
                directions[v] = (float)(sinT * cosP);
                directions[v + 1] = (float)(sinT * sinP);
                directions[v + 2] = (float)cosT;
            }
        }

        var indices = new List<uint>(segments * rings * 6);
        for (var i = 0; i < rings; i++)
        {
            for (var j = 0; j < segments; j++)
            {
                var a = (uint)(i * stride + j);
                var b = a + (uint)stride;
                if (i != 0) indices.AddRange([a, b, a + 1]);                 // degenerate at the north pole
                if (i != rings - 1) indices.AddRange([a + 1, b, b + 1]);     // degenerate at the south pole
            }
        }
        return (directions, indices.ToArray());
    }
}
