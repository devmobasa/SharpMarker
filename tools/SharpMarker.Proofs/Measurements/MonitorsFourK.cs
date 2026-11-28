using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Measurements;

/// <summary>
/// The overlay across two 3840×2160 outputs at scale 5/3, side by side, as on the owner's desktop: one long whiteboard stroke drawn
/// across both, then the paint time of every frame each monitor drew during it and the application's memory once it is sharp. It
/// records what it measures; it fails only when the stroke is not drawn or a receipt is missing.
/// </summary>
internal static class MonitorsFourK
{
    internal static readonly Proof Proof = new( ProofGroups.Measure, LocalNames.MonitorsFourK,
        "Paint times on both monitors and memory with the overlay across two 4K outputs at scale 5/3.", [ProofOptions.AppOption], [], [], Run );

    private const int Pixels = 3840;

    private const int PixelsHigh = 2160;

    private const double Scale = 1.6666666;

    /// <summary>One output's logical width at scale 5/3.</summary>
    private const int LogicalWidth = 2304;

    private const int LogicalHeight = 1296;

    private const int StrokePoints = 40;

    private const double NinetyFifth = 0.95;

    private const int KibPerMib = 1024;

    private const int BytesPerMib = 1024 * 1024;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, Pixels, PixelsHigh, Scale, cancellation: cancellation )
            .ConfigureAwait( false );

        await Demos.MonitorSteps
            .AddSecond( overlay, "mode=\"3840x2160@60\",position=\"2304x0\",scale=1.666667" )
            .ConfigureAwait( false );

        var (app, _) = await Demos.MonitorSteps
            .Launch( overlay, LocalNames.FourKJson, null, [PropertyNames.TEST, Demos.MonitorSteps.Second], cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 1000, cancellation )
            .ConfigureAwait( false );

        var before = app.Log.Length;
        await overlay
            .Gesture( Stroke( ), LogicalWidth * 2, LogicalHeight, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "The stroke across both 4K monitors", cancellation: cancellation )
            .ConfigureAwait( false );

        var log = app.Log[before..];
        var memory = await Memory( overlay, app, cancellation )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.ToolbarMonitor] = Times( log, LocalNames.ToolbarFrame ),
            [LocalNames.OtherMonitor] = Times( log, LocalNames.MirrorFrame ),
            [LocalNames.Memory] = memory
        };
    }

    /// <summary>A press on the left monitor, a wave through forty points to the far side of the right one, and the release.</summary>
    private static string Stroke( )
    {
        var script = new StringBuilder( "move 300 600\nsleep 200\ndown\npath" );
        for ( var index = 1; index <= StrokePoints; index++ )
        {
            var x = 300 + index * 100;
            var y = 600 + ( int ) (200 * Math.Sin( index / 3.0 ));
            script.Append( CultureInfo.InvariantCulture, $" {x},{y}" );
        }

        return script
            .Append( "\nsleep 200\nup" )
            .ToString( );
    }

    /// <summary>The count, median, 95th percentile and slowest paint times of the log lines that carry <paramref name="tag"/>, in milliseconds.</summary>
    private static JsonObject Times( string log, string tag )
    {
        var times = log
            .Split( '\n' )
            .Where( line => line.Contains( tag, StringComparison.Ordinal ) )
            .Select( RenderMilliseconds )
            .Order( )
            .ToArray( );

        Proof.Require( times.Length > 0, "No frames were painted during the stroke on one of the monitors." );

        return new JsonObject
        {
            [LocalNames.Frames] = times.Length,
            [LocalNames.MedianMs] = Math.Round( times[times.Length / 2], 2 ),
            [LocalNames.P95Ms] = Math.Round( times[Math.Min( times.Length - 1, ( int ) (times.Length * NinetyFifth) )], 2 ),
            [LocalNames.MaxMs] = Math.Round( times[^1], 2 )
        };
    }

    /// <summary>The application's own memory receipt once its frame is sharp: managed heap and resident set, in MiB.</summary>
    private static async Task<JsonObject> Memory( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        var path = overlay.Private( "TMPDIR", LocalNames.MemoryJson );
        await app
            .Send( LocalNames.MemoryCommand + " " + path )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( path ) && new FileInfo( path ).Length > 0, app.Process, "The memory receipt", 15, cancellation )
            .ConfigureAwait( false );

        var receipt = JsonNode.Parse( File.ReadAllText( path ) )!.AsObject( );
        var smaps = receipt[LocalNames.SmapsAfter]!.GetValue<string>( );
        var resident = ResidentKib( smaps );

        return new JsonObject
        {
            [LocalNames.ResidentMib] = Math.Round( resident / ( double ) KibPerMib, 1 ),
            [LocalNames.ManagedHeapMib] = Math.Round( receipt[LocalNames.ManagedHeapBytes]!.GetValue<long>( ) / ( double ) BytesPerMib, 1 )
        };
    }

    /// <summary>The number after <c>render_ms=</c> in a frame log line.</summary>
    private static double RenderMilliseconds( string line )
    {
        var value = line[(line.IndexOf( LocalNames.RenderMs, StringComparison.Ordinal ) + LocalNames.RenderMs.Length)..];
        var end = value.IndexOf( ' ', StringComparison.Ordinal );

        return double.Parse( end < 0 ? value : value[..end], CultureInfo.InvariantCulture );
    }

    /// <summary>The resident set in KiB from <c>smaps_rollup</c> text.</summary>
    private static long ResidentKib( string smaps )
    {
        var line = smaps
            .Split( '\n' )
            .First( candidate => candidate.StartsWith( LocalNames.Rss, StringComparison.Ordinal ) );

        return long.Parse( line[LocalNames.Rss.Length..].Replace( LocalNames.Kib, "", StringComparison.Ordinal ).Trim( ), CultureInfo.InvariantCulture );
    }
}

file static class LocalNames
{
    internal const string FourKJson = "four-k.json";

    internal const string Frames = "frames";

    internal const string ManagedHeapBytes = "ManagedHeapBytes";

    internal const string ManagedHeapMib = "managed_heap_mib";

    internal const string MaxMs = "max_ms";

    internal const string MedianMs = "median_ms";

    internal const string Memory = "memory";

    internal const string MemoryCommand = "memory";

    internal const string MemoryJson = "memory.json";

    internal const string MonitorsFourK = "monitors-4k";

    internal const string MirrorFrame = "[mirror] output=";

    internal const string RenderMs = "render_ms=";

    internal const string Rss = "Rss:";

    internal const string Kib = "kB";

    internal const string ToolbarFrame = "[baseline ";

    internal const string OtherMonitor = "other_monitor";

    internal const string P95Ms = "p95_ms";

    internal const string ResidentMib = "resident_mib";

    internal const string SmapsAfter = "SmapsAfter";

    internal const string ToolbarMonitor = "toolbar_monitor";
}
