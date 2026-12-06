using StreamlineBuilder;

var port = 48750;
var segments = 64;
var rings = 32;
var minRadius = 1.0;
var maxRadius = 10.0;
var duration = 60.0;
var verbose = false;

try
{
    for (var i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--port": port = int.Parse(args[++i]); break;
            case "--segments": segments = int.Parse(args[++i]); break;
            case "--rings": rings = int.Parse(args[++i]); break;
            case "--min-radius": minRadius = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
            case "--max-radius": maxRadius = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
            case "--duration": duration = double.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
            case "--verbose": verbose = true; break;
            default: throw new ArgumentException($"Unknown option '{args[i]}'");
        }
    }
}
catch (Exception e) when (e is ArgumentException or FormatException or IndexOutOfRangeException)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine("Usage: StreamlineBuilder [--port 48750] [--segments 64] [--rings 32] [--min-radius 1] [--max-radius 10] [--duration 60] [--verbose]");
    return 2;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

var source = new SphereGeometrySource(segments, rings, minRadius, maxRadius, duration);
await new StreamlineServer(source, port, verbose).RunAsync(cts.Token);
return 0;
