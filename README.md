# StreamlineBuilder

C# (.NET 8) TCP server that produces geometry for the **StreamlinePlugin** Blender add-on (separate repo).
It listens on `127.0.0.1` only and answers requests with a triangle mesh with per-vertex normals.
Protocol: [docs/PROTOCOL.md](docs/PROTOCOL.md).

Test geometry: a UV sphere centered at the registered object seed, whose radius grows linearly from 1 to 10 over 60 seconds (clamped afterwards).
Add your own geometry by implementing `IGeometrySource` (`src/IGeometrySource.cs`).
For actual BoonOrg vector-field integration use the separate `BoonOrg.StreamlineBuilder` project.
This server and the plugin use protocol version 3; versions 1 and 2 are incompatible.

## Run

```powershell
dotnet run --project src -c Release -- [--port 48750] [--segments 64] [--rings 32] `
    [--min-radius 1] [--max-radius 10] [--duration 60] [--verbose]
```

Stop with Ctrl+C.
