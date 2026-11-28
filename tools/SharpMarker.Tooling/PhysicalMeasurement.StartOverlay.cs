using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static SharpMarker.Tooling.ReceiptValues;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public static partial class PhysicalMeasurement
{
    private static async Task<Process> StartOverlay( MeasurementRequest request, HarnessProcesses processes, string gesture,
        Dictionary<string, string> environment, int width, int height, CancellationToken cancellation )
    {
        var session = Path.Combine( environment[ConfigTokens.EnvironmentNames.XDGSTATEHOME], LocalNames.SeedWayscriber );
        var command = new List<string>
        {
            request.Binary,
            CliOptions.Active,
            LocalNames.Mode,
            "transparent",
            LocalNames.Verbose
        };

        await Checked( request.Dotnet, [
                request.SeedProbe, LocalNames.Seed, session, request.Shapes.ToString( CultureInfo.InvariantCulture ),
                width.ToString( CultureInfo.InvariantCulture ), height.ToString( CultureInfo.InvariantCulture )
            ], environment, cancellation )
            .ConfigureAwait( false );

        command.AddRange( [LocalNames.Session, session] );
        environment[LocalNames.WAYSCRIBERFRACTIONALSCALE] = request.Fractional ? "1" : "0";

        var configHome = environment[ConfigTokens.EnvironmentNames.XDGCONFIGHOME];
        var config = Path.Combine( configHome, ConfigTokens.PathNames.Wayscriber, ConfigTokens.PathNames.ConfigJson );

        Directory.CreateDirectory( Path.GetDirectoryName( config )! );
        await File
            .WriteAllTextAsync( config, Settings( request )
                .ToJsonString( ), cancellation )
            .ConfigureAwait( false );

        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( config, UnixFileMode.UserRead | UnixFileMode.UserWrite );
        }

        environment[EnvironmentNames.WAYLANDDEBUG] = "client";

        return processes.Spawn( command, gesture, environment, wire: true );
    }

    /// <summary>Every supported gesture, or the non-empty subset the request names, in the order it names them.</summary>
    internal static string[] Gestures( MeasurementRequest request )
    {
        var supported = BaselineGestures
            .Ordinary.Concat( ["zoom", "pan"] )
            .ToArray( );

        if ( request.Gestures is null )
        {
            return supported;
        }

        if ( request.Gestures.Count == 0 || request.Gestures.Any( name => !supported.Contains( name, StringComparer.Ordinal ) ) )
        {
            throw new ArgumentException( "Use a non-empty subset of the supported gestures." );
        }

        return [.. request.Gestures];
    }

    private static JsonObject Settings( MeasurementRequest request )
    {
        return new JsonObject
        {
            [PropertyNames.SchemaVersion] = 1,
            [PropertyNames.Overlay] = new JsonObject { [PropertyNames.PreferredOutput] = request.Monitor },
            [PropertyNames.Toolbar] = request.Toolbar?.DeepClone( ) ??
                                      new JsonObject
                                      {
                                          [PropertyNames.Layout] = "Regular",
                                          [PropertyNames.PositionX] = 0,
                                          [PropertyNames.PositionY] = 0,
                                          [PropertyNames.RememberState] = false,
                                          [PropertyNames.QuickColors] = request.FinishedToolbar,
                                          [PropertyNames.Presets] = request.FinishedToolbar
                                      },
            [PropertyNames.Session] = new JsonObject { [PropertyNames.AutosaveSeconds] = 0 }
        };
    }

    private static void RequireCursorRestored( JsonObject receipt )
    {
        if ( !Flag( receipt[PropertyNames.Restored] ) )
        {
            throw new IOException( "Original cursor restoration was not confirmed; inspect cursor-restore.json." );
        }
    }

    private static async Task WarmView( MeasurementRequest request, PointerDevice pointer, Process app, string tracePath, int width, int height,
        CancellationToken cancellation )
    {
        var offset = File.ReadAllText( tracePath ).Length;

        for ( var step = 0; step < 5; step++ )
        {
            await pointer
                .Send( LocalNames.ModsCtrlAltKeyEqualModsNone, cancellation )
                .ConfigureAwait( false );

            await pointer
                .Barrier( cancellation )
                .ConfigureAwait( false );

            if ( step == 0 )
            {
                await HarnessWait
                    .Until( ( ) => OverlayProof.ViewPresented( File.ReadAllText( tracePath ), request.Monitor, width, height, offset ), app,
                        "Frozen view capture presentation", TimeSpan.FromSeconds( 6 ), cancellation )
                    .ConfigureAwait( false );
            }
        }
    }

    private static JsonObject Analyze( MeasurementRequest request, HarnessProcesses processes, string tracePath, string gesture, double start, double end,
        double settled, JsonObject monitor )
    {
        var trace = File.ReadAllText( tracePath ) + "\n" + File.ReadAllText( processes.TracePath( gesture ) );
        var surface = Regex.Match( trace, RegexPatterns.GetLayerSurfaceWlSurfaceD );
        if ( !surface.Success || end <= start )
        {
            throw new InvalidDataException( "Missing surface or measurement crossed UTC midnight; rerun." );
        }

        var surfaceId = int.Parse( surface.Groups[1].Value, CultureInfo.InvariantCulture );
        var (bufferWidth, bufferHeight) = BufferSize( trace, surfaceId );
        var period = 1000 / Number( monitor[PropertyNames.RefreshRate] );
        var result = WaylandTrace.Analyze( trace, surfaceId, start, end, bufferWidth, bufferHeight,
            period );

        if ( Number( result[ProtocolNames.RenderTimes]?[PropertyNames.Samples] ) == 0 || Number( result[ProtocolNames.FrameCallbacks] ) == 0 )
        {
            throw new InvalidDataException( "No instrumented render or frame-callback samples: " + gesture );
        }

        if ( gesture is TokenNames.Zoom or TokenNames.Pan )
        {
            result[ProtocolNames.SettleWindow] = WaylandTrace.Analyze( trace, surfaceId, end, settled, bufferWidth, bufferHeight,
                period );
        }

        result[ProtocolNames.BufferWidth] = bufferWidth;
        result[LocalNames.BufferHeight] = bufferHeight;

        return result;
    }

    private static string MotionCommand( string gesture, int step )
    {
        var (x, y) = BaselineGestures.MotionPoint( gesture, step );

        return $"warp {x} {y}";
    }

    private static long Rss( Process child )
    {
        var match = Regex.Match( File.ReadAllText( $"/proc/{child.Id}/status" ), LocalNames.MVmRSSSD );

        return long.Parse( match.Groups[1].Value, CultureInfo.InvariantCulture );
    }

    private static Task Screenshot( MeasurementRequest request, IReadOnlyDictionary<string, string> environment, string name,
        CancellationToken cancellation ) =>
        Checked( LocalNames.Grim, [CliOptions.O, request.Monitor, Path.Combine( request.Output, name + PathNames.Png )], environment, cancellation );

    private static async Task Checked( string command, IEnumerable<string> arguments, IReadOnlyDictionary<string, string> environment,
        CancellationToken cancellation )
    {
        var result = await ToolProcess
            .Run( command, arguments, environment: environment, timeout: TimeSpan.FromSeconds( 30 ), cancellation: cancellation )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( command + " failed: " + result.Error );
        }
    }

    internal static Task WriteReceipt( string path, JsonNode receipt, CancellationToken cancellation = default ) =>
        File.WriteAllTextAsync( path, receipt.ToJsonString( ReceiptJson ) + "\n", cancellation );
}

file static class LocalNames
{
    internal const string BufferHeight = "buffer_height";

    internal const string Grim = "grim";

    internal const string Mode = "--mode";

    internal const string ModsCtrlAltKeyEqualModsNone = "mods ctrl-alt\nkey equal\nmods none";

    internal const string MVmRSSSD = "(?m)^VmRSS:\\s*(\\d+)";

    internal const string Seed = "--seed";

    internal const string SeedWayscriber = "seed.wayscriber";

    internal const string Session = "--session";

    internal const string WAYSCRIBERFRACTIONALSCALE = "WAYSCRIBER_FRACTIONAL_SCALE";

    internal const string Verbose = "--verbose";
}
