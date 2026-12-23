using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SharpMarker.Proofs.Validation;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Measurements;

/// <summary>
/// How long an explicit freeze hides the overlay on an owned 3840x2160 output at scale 5/3: from the compositor presenting the transparent
/// frame to its presenting the restored one, both on the presentation clock. Each freeze also reports how its acquisition started and the
/// steps between. Every freeze must appear complete in the application's capture trace, and no frozen desktop may hold anything the overlay
/// showed when it was frozen: its stroke, toolbar, status bar or pointer, and the first restored frame must already show the frozen pixels.
/// With a forced backend and at least 24 freezes, the hidden time is gated too.
/// </summary>
internal static class CaptureBlink
{
    internal const string IterationsOption = "--iterations";

    internal const string BackendOption = "--backend";

    internal static readonly Proof Proof = new( ProofGroups.Measure, ProtocolNames.CaptureBlink,
        "Explicit freezes on an owned 4K output at 5/3: how long the overlay stays hidden, on presentation timestamps (--iterations 24 --backend ext).",
        [ProofOptions.AppOption], [IterationsOption, BackendOption], [], Run );

    private const int Width = 3840;

    private const int Height = 2160;

    /// <summary>The fewest freezes, through one forced backend, that the timing gate judges.</summary>
    private const int GateFreezes = 24;

    /// <summary>The longest median and 90th percentile hidden time the gate allows, in milliseconds.</summary>
    private const double GateMedian = 55, GateP90 = 70;

    /// <summary>The steps of a freeze, each from one capture-trace phase to the next.</summary>
    private static readonly string[] Steps =
    [
        ProtocolNames.HidePresentMs, ProtocolNames.BarrierMs, ProtocolNames.AcquireMs, ProtocolNames.RestoreRenderMs, ProtocolNames.RestorePresentMs,
        ProtocolNames.HiddenMs
    ];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var iterations = Measurement.Count( options, IterationsOption, 24 );
        if ( iterations < 1 )
        {
            throw new ArgumentException( IterationsOption + " takes at least one freeze" );
        }

        var backend = Measurement
            .Choices( options, BackendOption, ["ext", "wlr"], [] )
            .SingleOrDefault( );

        Measurement.RequireEmpty( options.Output );
        await using var overlay = await OwnedOverlay
            .Start( options, Width, Height, 5d / 3, cancellation: cancellation )
            .ConfigureAwait( false );

        using var reference = Png.Load( await overlay
            .Screenshot( ProtocolNames.ReferencePng )
            .ConfigureAwait( false ) );

        var config = overlay.Config( ProtocolNames.BlinkJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [PropertyNames.Capture] = new JsonObject { [ToolingTokens.PropertyNames.AllowPortalFallback] = false },
                [PropertyNames.Logging] = new JsonObject { [PropertyNames.MinimumLevel] = "Debug" }
            } );

        var environment = new Dictionary<string, string> { [ToolingTokens.EnvironmentNames.WAYSCRIBERCADENCETRACE] = "1" };
        if ( backend is not null )
        {
            environment[ToolingTokens.EnvironmentNames.WAYSCRIBERCAPTURE] = backend;
        }

        var app = await overlay
            .Launch( "blink", [
                CliOptions.Daemon, CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config,
                CliOptions.Session, overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.BlinkWayscriber )
            ], environment, cancellation: cancellation )
            .ConfigureAwait( false );

        var leaks = new JsonArray( );
        for ( var index = 0; index < iterations; index++ )
        {
            leaks.Add( await Freeze( overlay, app, reference, index, cancellation )
                .ConfigureAwait( false ) );
        }

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var log = app.Log;
        await File
            .WriteAllTextAsync( Path.Combine( overlay.Output, PathNames.AppLog ), log, cancellation )
            .ConfigureAwait( false );

        var freezes = Freezes( log );
        var report = new JsonObject
        {
            [ToolingTokens.PropertyNames.Output] = $"{Width}x{Height}",
            [ToolingTokens.PropertyNames.Scale] = "5/3",
            [PropertyNames.Backend] = backend ?? "any",
            [PropertyNames.Iterations] = iterations,
            [PropertyNames.Percentiles] = "nearest rank",
            [PropertyNames.Barriers] = Counts( freezes, PropertyNames.Barrier ),
            [PropertyNames.Captures] = Counts( freezes, PropertyNames.Capture ),
            [PropertyNames.Steps] = new JsonObject( Steps.Select( step => KeyValuePair.Create( step, ( JsonNode? ) Summary( freezes, step ) ) ) ),
            [ProtocolNames.LeakedPixels] = leaks,
            [ToolingTokens.PropertyNames.Gate] = Gate( freezes, backend, iterations ),
            [PropertyNames.Freezes] = new JsonArray( [.. freezes] )
        };

        OverlayValidation.Write( Path.Combine( overlay.Output, PathNames.FreezesJson ), report );
        Proof.Require( freezes.Count == iterations, $"The capture trace holds {freezes.Count} complete freezes of {iterations}; see app.log" );
        Proof.Require( leaks.All( count => count!.GetValue<int>( ) == 0 ), "A frozen desktop holds what the overlay showed; see difference-*.png" );
        Proof.Require( freezes.All( freeze => freeze[ProtocolNames.RestoredFrozen]!.GetValue<bool>( ) ),
            "A freeze restored the overlay before its frozen pixels could show; see freezes.json" );

        Proof.Require(
            freezes.All( freeze => freeze[PropertyNames.Capture]!.GetValue<string>( ) is var used &&
                                   used != TokenNames.TokenNamesNone &&
                                   (backend is null || used == backend) ),
            $"Not every freeze was captured directly, by the forced {backend ?? "any"} backend; see freezes.json" );

        Proof.Require( report[ToolingTokens.PropertyNames.Gate]![ToolingTokens.PropertyNames.Passed]
                           ?.GetValue<bool>( ) !=
                       false, "The overlay stayed hidden longer than the gate allows; see freezes.json" );

        return report;
    }

    /// <summary>
    /// Draws a stroke, freezes, and undoes the stroke while the freeze holds, then hides the toolbar and status bar: the screen then shows
    /// only the frozen desktop, which must match the desktop before the overlay opened everywhere, under the stroke, the chrome and the
    /// pointer included. Returns how many pixels differ.
    /// </summary>
    private static async Task<int> Freeze( OwnedOverlay overlay, OverlayApp app, SkiaSharp.SKBitmap reference, int index, CancellationToken cancellation )
    {
        var row = Height * 3 / 10;
        await overlay
            .Point( $"warp {Width / 5} {row}\ndown\nwarp {Width * 4 / 5} {row}\nup", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Demos.SceneRecords.Records( snapshot )
                                            .Count ==
                                        1 &&
                                        Chrome( snapshot ), "A stroke must be drawn under the toolbar and status bar", cancellation: cancellation )
            .ConfigureAwait( false );

        if ( index == 0 )
        {
            // The control: the same comparison sees the stroke and the chrome while the overlay draws them.
            using var live = Png.Load( await overlay
                .Screenshot( ProtocolNames.DrawnPng )
                .ConfigureAwait( false ) );

            Proof.Require( Differing( live, reference, [] ) > 1000, "The leak check must see the stroke and chrome while the overlay draws them" );
        }

        await overlay
            .Chord( PropertyNames.F, "ctrl", "shift" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                                            .State[PropertyNames.Viewport]?[PropertyNames.Frozen]?[PropertyNames.Verified]
                                            ?.GetValue<bool>( ) ==
                                        true, "Ctrl+Shift+F must freeze verified desktop pixels", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Demos.SceneRecords.Records( snapshot )
                                            .Count ==
                                        0 &&
                                        snapshot
                                            .State[PropertyNames.Viewport]?[PropertyNames.Frozen] is not null,
                "Undo must remove the stroke and keep the freeze",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await ToggleChrome( overlay, app, false, cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 200, cancellation )
            .ConfigureAwait( false );

        var drawn = await app
            .Snapshot( $"overlay-{index}.png", cancellation )
            .ConfigureAwait( false );

        using var shot = Png.Load( await overlay
            .Screenshot( $"frozen-{index}.png" )
            .ConfigureAwait( false ) );

        var differing = Differing( shot, reference, Widgets( drawn ) );
        if ( differing > 0 )
        {
            Png.SaveDifference( reference, shot, Path.Combine( overlay.Output, $"difference-{index}.png" ) );
        }

        await ToggleChrome( overlay, app, true, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .State[PropertyNames.Viewport]?[PropertyNames.Frozen] is null, "Escape must go live", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        return differing;
    }

    /// <summary>Whether the overlay draws its toolbar and status bar.</summary>
    private static bool Chrome( AppSnapshot snapshot ) => snapshot
        .Ui.OfType<JsonObject>( )
        .Select( node => node[PropertyNames.Key]
                             ?.GetValue<string>( ) ??
                         "" )
        .Any( key => key == TokenNames.Status || key.StartsWith( "toolbar", StringComparison.Ordinal ) );

    /// <summary>Shift+F9 shows or hides the toolbar and F12 the status bar; neither ends a freeze.</summary>
    private static async Task ToggleChrome( OwnedOverlay overlay, OverlayApp app, bool shown, CancellationToken cancellation )
    {
        await overlay
            .Chord( PropertyNames.F9, "shift" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F12 )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Chrome( snapshot ) == shown &&
                                        snapshot
                                            .State[PropertyNames.Viewport]?[PropertyNames.Frozen] is not null,
                shown ? "Shift+F9 and F12 must show the toolbar and status bar" : "Shift+F9 and F12 must hide the toolbar and status bar",
                cancellation: cancellation )
            .ConfigureAwait( false );
    }

    /// <summary>
    /// The native rectangles of the widgets the overlay still draws over the frozen desktop, such as the Frozen and zoom pills, two pixels
    /// wider each way for their antialiased edges.
    /// </summary>
    private static List<SkiaSharp.SKRectI> Widgets( AppSnapshot snapshot )
    {
        const double scale = 5d / 3;

        static int Edge( JsonObject node, string side, int grow ) =>
            ( int ) (grow < 0 ? Math.Floor( node[side]!.GetValue<double>( ) * scale ) : Math.Ceiling( node[side]!.GetValue<double>( ) * scale )) + grow;

        return
        [
            .. snapshot
                .Ui.OfType<JsonObject>( )
                .Where( node => node[PropertyNames.Kind]
                                    ?.GetValue<string>( ) ==
                                TokenNames.WidgetVisual )
                .Select( node =>
                    new SkiaSharp.SKRectI( Edge( node, "Left", -2 ), Edge( node, "Top", -2 ), Edge( node, "Right", 2 ), Edge( node, "Bottom", 2 ) ) )
        ];
    }

    /// <summary>The pixels of the output, outside the overlay's widgets, that differ from the desktop by more than a small tolerance.</summary>
    private static int Differing( SkiaSharp.SKBitmap shot, SkiaSharp.SKBitmap reference, List<SkiaSharp.SKRectI> widgets )
    {
        var shown = Png.Bgra( shot );
        var desktop = Png.Bgra( reference );
        var differing = 0;
        for ( var at = 0; at < shown.Length; at += 4 )
        {
            var pixel = at / 4;
            if ( widgets.Any( widget => widget.Contains( pixel % Width, pixel / Width ) ) )
            {
                continue;
            }

            if ( Math.Abs( shown[at] - desktop[at] ) + Math.Abs( shown[at + 1] - desktop[at + 1] ) + Math.Abs( shown[at + 2] - desktop[at + 2] ) > 24 )
            {
                differing++;
            }
        }

        return differing;
    }

    /// <summary>
    /// The hidden-time gate: with a forced backend and at least <see cref="GateFreezes"/> freezes, the median and 90th percentile, by nearest
    /// rank, must stay within their limits. Fewer freezes, or no forced backend, report the limits without judging.
    /// </summary>
    private static JsonObject Gate( IReadOnlyList<JsonObject> freezes, string? backend, int iterations )
    {
        var hidden = Summary( freezes, ProtocolNames.HiddenMs );
        var gate = new JsonObject
        {
            [ProtocolNames.FreezesRequired] = GateFreezes,
            [ProtocolNames.MedianMsMax] = GateMedian,
            [ProtocolNames.P90MsMax] = GateP90
        };

        if ( backend is null || iterations < GateFreezes || hidden[PropertyNames.Median] is null )
        {
            gate[ToolingTokens.PropertyNames.Passed] = null;
            gate[ToolingTokens.PropertyNames.Reason] = backend is null ? "no forced backend" : $"fewer than {GateFreezes} freezes";

            return gate;
        }

        gate[ToolingTokens.PropertyNames.Passed] =
            hidden[PropertyNames.Median]!.GetValue<double>( ) <= GateMedian && hidden[PropertyNames.P90]!.GetValue<double>( ) <= GateP90;

        return gate;
    }

    /// <summary>
    /// The complete freezes in the capture trace, in order. A freeze is complete when each of its phases appears exactly once and both of
    /// its commits were presented on one clock; anything else is left out, so the count shows it.
    /// </summary>
    internal static List<JsonObject> Freezes( string log )
    {
        var freezes = new List<JsonObject>( );
        var entries = Trace( log );
        foreach ( var operation in entries
                     .Select( entry => entry.Operation )
                     .Distinct( ) )
        {
            var phases = entries
                .Where( entry => entry.Operation == operation )
                .ToList( );

            if ( phases
                     .Select( entry => entry.Clock )
                     .Distinct( )
                     .Count( ) !=
                 1 ||
                 phases
                     .GroupBy( entry => entry.Phase )
                     .Any( group => group.Count( ) > 1 ) )
            {
                continue;
            }

            Entry? Phase( string name ) => phases.FirstOrDefault( entry => entry.Phase == name );

            var barrier = phases.FirstOrDefault( entry => entry.Phase.StartsWith( ProtocolNames.Barrier, StringComparison.Ordinal ) );
            if ( Phase( ProtocolNames.HiddenCommit ) is not { } hidden ||
                 Phase( ProtocolNames.HiddenPresented ) is not { } shown ||
                 barrier is null ||
                 barrier.Phase == ProtocolNames.BarrierCanceled ||
                 Phase( ProtocolNames.RestoreRequested ) is not { } requested ||
                 Phase( ProtocolNames.RestoreCommit ) is not { } restore ||
                 Phase( ProtocolNames.RestorePresented ) is not { } restored )
            {
                continue;
            }

            freezes.Add( new JsonObject
            {
                [PropertyNames.Operation] = operation,
                [PropertyNames.Barrier] = barrier.Phase[ProtocolNames.Barrier.Length..],

                // The first restored frame must already show the frozen pixels: the overlay returns with them, never live in between.
                [ProtocolNames.RestoredFrozen] = Phase( ProtocolNames.RestoreFrozen ) is not null,

                // A backend counts only when the worker turned its frame into the frozen pixels.
                [PropertyNames.Capture] =
                    Phase( ProtocolNames.RasterDone ) is not null &&
                    phases.FirstOrDefault( entry => entry.Phase is ProtocolNames.DirectExt or ProtocolNames.DirectWlr ) is { } direct
                        ? direct.Phase[ProtocolNames.Direct.Length..]
                        : "none",
                [ProtocolNames.HidePresentMs] = Milliseconds( shown.Presented - hidden.Now ),
                [ProtocolNames.BarrierMs] = Milliseconds( barrier.Now - hidden.Now ),
                [ProtocolNames.AcquireMs] = Milliseconds( requested.Now - barrier.Now ),
                [ProtocolNames.RestoreRenderMs] = Milliseconds( restore.Now - requested.Now ),
                [ProtocolNames.RestorePresentMs] = Milliseconds( restored.Presented - restore.Now ),
                [ProtocolNames.HiddenMs] = Milliseconds( restored.Presented - shown.Presented )
            } );
        }

        return freezes;
    }

    private static JsonObject Summary( IReadOnlyList<JsonObject> freezes, string step )
    {
        var values = freezes
            .Select( freeze => freeze[step]!.GetValue<double>( ) )
            .Order( )
            .ToArray( );

        if ( values.Length == 0 )
        {
            return new JsonObject( );
        }

        double Percentile( double fraction ) => values[Math.Max( 0, ( int ) Math.Ceiling( fraction * values.Length ) - 1 )];

        return new JsonObject
        {
            [PropertyNames.Median] = Percentile( 0.5 ),
            [PropertyNames.P90] = Percentile( 0.9 ),
            [PropertyNames.Min] = values[0],
            [PropertyNames.Max] = values[^1]
        };
    }

    private static JsonObject Counts( IEnumerable<JsonObject> freezes, string key ) => new( freezes
        .GroupBy( freeze => freeze[key]!.GetValue<string>( ) )
        .Select( group => KeyValuePair.Create( group.Key, ( JsonNode? ) group.Count( ) ) ) );

    private static double Milliseconds( long nanoseconds ) => Math.Round( nanoseconds / 1e6, 2 );

    /// <summary>The capture trace's steps in the order recorded: each runtime writes its own when it closes.</summary>
    internal static List<Entry> Trace( string log ) =>
    [
        .. CaptureLine
            .Matches( log )
            .Select( match => new Entry( match.Groups[ToolingTokens.PropertyNames.Phase].Value,
                ulong.Parse( match.Groups[PropertyNames.Op].Value, CultureInfo.InvariantCulture ),
                int.Parse( match.Groups[PropertyNames.Clock].Value, CultureInfo.InvariantCulture ),
                long.Parse( match.Groups[PropertyNames.Now].Value, CultureInfo.InvariantCulture ),
                long.Parse( match.Groups[PropertyNames.Presented].Value, CultureInfo.InvariantCulture ) ) )
    ];

    /// <summary>One capture-trace step: its operation, or 0 for none, and when it happened on the presentation clock.</summary>
    internal sealed record Entry( string Phase, ulong Operation, int Clock, long Now, long Presented );

    private static readonly Regex CaptureLine = new( RegexPatterns.CapturePhasePhaseWOpOpDClockClockDNowNsNowDPresentedNsPresentedD );
}
