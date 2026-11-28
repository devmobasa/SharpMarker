using System.Globalization;
using System.Text.Json.Nodes;
using SharpMarker.Proofs.Validation;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Measurements;

/// <summary>
/// Runtime memory of the confined Native AOT application on an owned 3840x2160 output at scale 5/3: after 20 warm-up cycles, 100
/// zoom/pan cycles, each ending at a sharp-frame barrier with a compacting GC before the sample. Three runs each at 200 and 10,000
/// shapes, then one idle run, each gated by the memory gate.
/// </summary>
internal static class RuntimeMemory
{
    internal static readonly Proof Proof = new( ProofGroups.Measure, LocalNames.RuntimeMemory,
        "Memory over 100 post-barrier, compacting-GC zoom/pan cycles of the confined Native AOT app on an owned 4K output.", [ProofOptions.AppOption], [], [],
        Run );

    private const int Warmup = 20;

    private const int Cycles = 120;

    private const int Width = 2304;

    private const int Height = 1296;

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        Measurement.RequireEmpty( options.Output );
        var results = new JsonObject
        {
            [ToolingTokens.ProtocolNames.PhysicalDisplay] = false,
            [LocalNames.Buffer] = new JsonArray( 4608, 2592 ),
            [ToolingTokens.ProtocolNames.BinarySha256] = MeasurementProvenance.HashFile( options.Application! ),
            [PropertyNames.Context] = "owned 3840x2160 output at 5/3, integer buffer scale 2; confined Native AOT app",
            [ToolingTokens.PropertyNames.Scenes] = new JsonArray( )
        };

        await using ( var overlay = await OwnedOverlay
                         .Start( options, 3840, 2160, 5d / 3, cancellation: cancellation )
                         .ConfigureAwait( false ) )
        {
            for ( var run = 0; run < 3; run++ )
            {
                foreach ( var count in new[] { 200, 10_000 } )
                {
                    await Case( overlay, results, count, run, idle: false, cancellation )
                        .ConfigureAwait( false );
                }
            }

            await Case( overlay, results, 200, 0, idle: true, cancellation )
                .ConfigureAwait( false );
        }

        OverlayValidation.Write( Path.Combine( options.Output, ToolingTokens.PathNames.ResultsJson ), results );
        RequireGates( results[ToolingTokens.PropertyNames.Scenes]!.AsArray( ) );
        var scenes = results[ToolingTokens.PropertyNames.Scenes]!
            .AsArray( )
            .Select( scene => new JsonObject
            {
                [ToolingTokens.PropertyNames.Shapes] = scene![ToolingTokens.PropertyNames.Shapes]!.DeepClone( ),
                [LocalNames.Run] = scene[LocalNames.Run]!.DeepClone( ),
                [LocalNames.Idle] = scene[LocalNames.Idle]!.DeepClone( ),
                [ToolingTokens.PropertyNames.Gate] = scene[ToolingTokens.PropertyNames.Gate]!.DeepClone( )
            } );

        return new JsonObject
        {
            [ToolingTokens.ProtocolNames.PhysicalDisplay] = false,
            [LocalNames.Buffer] = results[LocalNames.Buffer]!.DeepClone( ),
            [PropertyNames.Context] = results[PropertyNames.Context]!.DeepClone( ),
            [LocalNames.Results] = LocalNames.ResultsJson,
            [ToolingTokens.PropertyNames.Scenes] = new JsonArray( [.. scenes] )
        };
    }

    /// <summary>
    /// Fails the measurement when any scene's memory gate failed, naming each one. Call it after results.json is written, so the
    /// receipts stay for review.
    /// </summary>
    internal static void RequireGates( JsonArray scenes )
    {
        var failed = scenes
            .OfType<JsonObject>( )
            .Where( scene => scene[ToolingTokens.PropertyNames.Gate]?[ToolingTokens.PropertyNames.Passed]
                                 ?.GetValue<bool>( ) !=
                             true )
            .Select( DescribeFailure )
            .ToArray( );

        Proof.Require( failed.Length == 0, "Memory gate failed; receipts are in results.json: " + string.Join( " | ", failed ) );
    }

    private static string DescribeFailure( JsonObject scene )
    {
        var shapes = scene[ToolingTokens.PropertyNames.Shapes];
        var run = scene[LocalNames.Run];
        var idle = scene[LocalNames.Idle]
                       ?.GetValue<bool>( ) ==
                   true
            ? ", idle"
            : "";

        var failures = scene[ToolingTokens.PropertyNames.Gate]?[ToolingTokens.PropertyNames.Failures]
                           ?.AsArray( )
                           .Select( failure => failure?.GetValue<string>( ) ) ??
                       [];

        var details = string.Join( "; ", failures );

        return $"{shapes} shapes, run {run}{idle}: {details}";
    }

    /// <summary>One seeded session measured over every cycle, or sampled while idle; the application must then exit cleanly.</summary>
    private static async Task Case( OwnedOverlay overlay, JsonObject results, int count, int run, bool idle, CancellationToken cancellation )
    {
        var label = $"{count}-{run}-{(idle ? "True" : "False")}";
        var session = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, $"memory-{label}.wayscriber" );
        await overlay
            .Seed( session, count, Width, Height, cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.MemoryJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false, [ToolingTokens.PropertyNames.AutosaveSeconds] = 0 },
                [PropertyNames.Toolbar] = new JsonObject
                {
                    [ToolingTokens.PropertyNames.PositionX] = 0,
                    [ToolingTokens.PropertyNames.PositionY] = 0,
                    [ToolingTokens.PropertyNames.RememberState] = false
                }
            } );

        var app = await overlay
            .Launch( LocalNames.App + label, [CliOptions.Active, CliOptions.Session, session, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        var receipts = new Receipts( overlay, app, $"memory-{label}" );
        try
        {
            await overlay
                .Gesture( "warp 1100 750", Width, Height, cancellation )
                .ConfigureAwait( false );

            await receipts
                .Next( LocalNames.Barrier, cancellation )
                .ConfigureAwait( false );

            var samples = new JsonArray( );
            for ( var cycle = 0; cycle < Cycles; cycle++ )
            {
                await Cycle( overlay, receipts, idle, cancellation )
                    .ConfigureAwait( false );

                var sample = await receipts
                    .Next( LocalNames.Memory, cancellation )
                    .ConfigureAwait( false );

                if ( cycle >= Warmup )
                {
                    sample[LocalNames.Cycle] = cycle - Warmup;
                    samples.Add( sample );
                }

                if ( cycle % 10 == 0 )
                {
                    Console.WriteLine( $"Memory run {run + 1}, {count} shapes, idle={idle}: cycle {cycle}" );
                }
            }

            results[ToolingTokens.PropertyNames.Scenes]!
                .AsArray( )
                .Add( new JsonObject
                {
                    [ToolingTokens.PropertyNames.Shapes] = count,
                    [LocalNames.Run] = run + 1,
                    [LocalNames.Idle] = idle,
                    [LocalNames.WarmupCycles] = Warmup,
                    [ToolingTokens.PropertyNames.Samples] = samples,
                    [ToolingTokens.PropertyNames.Gate] = MeasurementGates.Memory( samples )
                } );

            OverlayValidation.Write( Path.Combine( overlay.Output, ToolingTokens.PathNames.ResultsJson ), results );
        }
        finally
        {
            if ( !app.Process.HasExited )
            {
                app.Signal( HarnessSignal.Terminate );
                Proof.Require( await app
                                   .Exit( 10 )
                                   .ConfigureAwait( false ) ==
                               0, "Confined diagnostics app failed at shutdown" );
            }

            await Task
                .Delay( 200, cancellation )
                .ConfigureAwait( false );
        }
    }

    /// <summary>Zoom in, pan there and back with the middle button, zoom out; each step waits for a sharp frame. Idle just waits.</summary>
    private static async Task Cycle( OwnedOverlay overlay, Receipts receipts, bool idle, CancellationToken cancellation )
    {
        if ( idle )
        {
            await Task
                .Delay( 500, cancellation )
                .ConfigureAwait( false );

            return;
        }

        await overlay
            .Chord( PropertyNames.Equal, "ctrl", "alt" )
            .ConfigureAwait( false );

        await receipts
            .Next( LocalNames.Barrier, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "warp 1100 750\ndown middle\nwarp 1140 770\nup middle", Width, Height, cancellation )
            .ConfigureAwait( false );

        await receipts
            .Next( LocalNames.Barrier, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "warp 1140 770\ndown middle\nwarp 1100 750\nup middle", Width, Height, cancellation )
            .ConfigureAwait( false );

        await receipts
            .Next( LocalNames.Barrier, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( LocalNames.Minus, "ctrl", "alt" )
            .ConfigureAwait( false );

        await receipts
            .Next( LocalNames.Barrier, cancellation )
            .ConfigureAwait( false );
    }

    /// <summary>
    /// The application's barrier and memory receipts: it answers each once its frame is sharp and no gesture is active, writing
    /// JSON to the private temporary folder, which is read and removed.
    /// </summary>
    private sealed class Receipts( OwnedOverlay overlay, OverlayApp app, string prefix )
    {
        private int _sequence;

        public async Task<JsonObject> Next( string command, CancellationToken cancellation )
        {
            var path = overlay.Private( "TMPDIR", $"{prefix}-{++_sequence}.json" );
            Proof.Require( !app.Process.HasExited,
                $"{app.Name} exited with {(app.Process.HasExited ? app.Process.ExitCode : 0)} before " + $"receipt {_sequence}; see {app.Name}.trace" );

            await app
                .Send( command + " " + path )
                .ConfigureAwait( false );

            await OwnedOverlay
                .Wait( ( ) => File.Exists( path ) && new FileInfo( path ).Length > 0, app.Process, app.Name + " " + command, 15, cancellation )
                .ConfigureAwait( false );

            var value = OverlayValidation.Read( path );
            File.Delete( path );

            return value;
        }
    }
}

file static class LocalNames
{
    internal const string App = "app-";

    internal const string Barrier = "barrier";

    internal const string Buffer = "buffer";

    internal const string Cycle = "cycle";

    internal const string Idle = "idle";

    internal const string Memory = "memory";

    internal const string MemoryJson = "memory.json";

    internal const string Minus = "minus";

    internal const string Results = "results";

    internal const string ResultsJson = "results.json";

    internal const string Run = "run";

    internal const string RuntimeMemory = "runtime-memory";

    internal const string WarmupCycles = "warmup_cycles";
}
