using System.Collections;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SharpMarker.Proofs.Validation;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Measurements;

/// <summary>
/// Frozen 4K zoom and pan with changing status chrome, measured on an owned 3840x2160 output at scale 5/3 behind a terminal
/// desktop. Every cached zoom frame must take the banded route with its damage inside the target, and the median transient p95
/// of zoom must stay within the 12 ms budget. With <c>--expect-slow</c> a pre-fix build must instead exceed it in every group.
/// </summary>
internal static class ViewRegression
{
    internal const string RunsOption = "--runs";

    internal const string ShapesOption = "--shapes";

    internal const string ModesOption = "--modes";

    internal const string ExpectSlowFlag = "--expect-slow";

    internal static readonly Proof Proof = new( ProofGroups.Measure, ProtocolNames.ViewRegression,
        "Frozen 4K zoom/pan with changing status chrome against the 12 ms zoom budget (--shapes 200,10000 --modes fractional,integer).",
        [ProofOptions.AppOption], [RunsOption, ShapesOption, ModesOption], [ExpectSlowFlag], Run );

    private const double ZoomBudget = 12;

    private static readonly string[] Gestures = ["zoom", "pan"];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var runs = Measurement.Count( options, RunsOption, 2 );
        if ( runs < 2 )
        {
            throw new ArgumentException( "At least two runs are required" );
        }

        var shapes = Measurement
            .Choices( options, ShapesOption, ["200", "10000"] )
            .Select( count => int.Parse( count, CultureInfo.InvariantCulture ) )
            .ToArray( );

        var modes = Measurement.Choices( options, ModesOption, ["fractional", "integer"] );
        var expectSlow = options.Arguments.Has( ExpectSlowFlag );
        Measurement.RequireEmpty( options.Output );
        var binary = options.Application!;
        var provenance = await Provenance( options.Root, binary, cancellation )
            .ConfigureAwait( false );

        var pointer = await HelperBuilder
            .Build( options.Root, Path.Combine( options.Output, ToolingTokens.PathNames.Input ), HelperKind.Pointer, cancellation )
            .ConfigureAwait( false );

        var measured = new JsonArray( );
        using ( var nested = new NestedCompositor( Path.Combine( options.Output, ToolingTokens.PathNames.Compositor ), Inherited( ), 3840, 2160, 5d / 3,
                   options.Aquamarine, halfPixel: true ) )
        {
            await nested
                .Start( cancellation: cancellation )
                .ConfigureAwait( false );

            nested.Spawn( [WidgetCommands.WestonTerminal], "desktop", confined: true );
            foreach ( var count in shapes )
            {
                for ( var index = 0; index < runs; index++ )
                {
                    foreach ( var mode in modes )
                    {
                        var folder = Directory.CreateDirectory( Path.Combine( options.Output, $"{count}-{index + 1}-{mode}" ) ).FullName;

                        var request = new MeasurementRequest( binary, pointer, OwnedOverlay.SeedProbe( options.Root ), options.Dotnet, folder, "TEST",
                            provenance, nested.Environment, PhysicalDisplay: false, Shapes: count, Fractional: mode == ToolingTokens.TokenNames.Fractional,
                            FinishedToolbar: true, Gestures: Gestures, Toolbar: Toolbar( ) );

                        measured.Add( await Measure( request, count, mode, cancellation )
                            .ConfigureAwait( false ) );

                        OverlayValidation.Write( Path.Combine( options.Output, ToolingTokens.PathNames.RunsJson ), measured );
                    }
                }
            }
        }

        var groups = new JsonArray( [.. shapes.SelectMany( count => modes.Select( mode => Group( measured, count, mode ) ) )] );
        var passed = groups.All( group => group![ProtocolNames.ZoomPass]!.GetValue<bool>( ) );
        OverlayValidation.Write( Path.Combine( options.Output, PathNames.GateJson ),
            new JsonObject
            {
                [PropertyNames.Provenance] = provenance,
                [ToolingTokens.ProtocolNames.PhysicalDisplay] = false,
                [ProtocolNames.StatusChangesDuringZoom] = true,
                [ProtocolNames.FrozenDesktopVerified] = true,
                [ToolingTokens.PropertyNames.Groups] = groups.DeepClone( ),
                [PropertyNames.Pass] = passed,
                [ProtocolNames.ExpectedSlow] = expectSlow
            } );

        Console.WriteLine( groups.ToJsonString( ) );
        if ( expectSlow )
        {
            Proof.Require( groups.All( group => OverlayValidation.Number( group![ProtocolNames.ZoomP95Ms] ) > ZoomBudget ),
                "Slow nested reproduction was not established in every group; do not continue" );
        }
        else
        {
            Proof.Require( passed, "Changing-chrome zoom gate failed; preserve receipts and report" );
        }

        return new JsonObject
        {
            [ToolingTokens.ProtocolNames.PhysicalDisplay] = false,
            [ToolingTokens.PropertyNames.Groups] = groups,
            [PropertyNames.Pass] = passed,
            [ProtocolNames.ExpectedSlow] = expectSlow,
            [ToolingTokens.PropertyNames.Runs] = ProtocolNames.RunsJson,
            [ToolingTokens.PropertyNames.Gate] = ProtocolNames.GateJson
        };
    }

    /// <summary>One run of both gestures, with the view-frame evidence of each gesture's measurement window.</summary>
    private static async Task<JsonObject> Measure( MeasurementRequest request, int count, string mode, CancellationToken cancellation )
    {
        var result = await PhysicalMeasurement
            .Run( request, cancellation )
            .ConfigureAwait( false );

        var evidence = new JsonObject( );
        foreach ( var (gesture, measurement) in result[ToolingTokens.PropertyNames.Gestures]!.AsObject( ) )
        {
            var window = measurement![ToolingTokens.ProtocolNames.MeasurementWindowS]!.AsArray( );
            var trace = await File
                .ReadAllTextAsync( Path.Combine( request.Output, gesture + ToolingTokens.PathNames.Trace ), cancellation )
                .ConfigureAwait( false );

            var frames = ViewFrames( trace, OverlayValidation.Number( window[0] ), OverlayValidation.Number( window[1] ) );
            evidence[gesture] = Evidence( frames );
            OverlayValidation.Write( Path.Combine( request.Output, gesture + PathNames.ViewFramesJson ), new JsonArray( [.. frames.Select( Json )] ) );
        }

        return new JsonObject
        {
            [ToolingTokens.PropertyNames.Shapes] = count,
            [ToolingTokens.PropertyNames.Mode] = mode,
            [ToolingTokens.PropertyNames.Gestures] = result[ToolingTokens.PropertyNames.Gestures]!.DeepClone( ),
            [PropertyNames.Diagnostics] = evidence,
            [ToolingTokens.ProtocolNames.BinarySha256] = MeasurementProvenance.HashFile( request.Binary )
        };
    }

    /// <summary>The application's transient view frames logged inside a measurement window, each as its name=value fields.</summary>
    internal static IReadOnlyList<IReadOnlyDictionary<string, string>> ViewFrames( string trace, double start, double end )
    {
        var frames = new List<IReadOnlyDictionary<string, string>>( );
        foreach ( Match match in Regex.Matches( trace, RegexPatterns.ViewFrame09N ) )
        {
            var when = WaylandTrace.Timestamp( "[" + match.Groups[1].Value + "]" );
            if ( when is not { } time || time < start || time > end )
            {
                continue;
            }

            var values = new Dictionary<string, string>( StringComparer.Ordinal );
            foreach ( Match field in Regex.Matches( match.Groups[2].Value, RegexPatterns.WS ) )
            {
                values[field.Groups[1].Value] = field.Groups[2].Value;
            }

            if ( values.GetValueOrDefault( ToolingTokens.PropertyNames.Transient ) == TokenNames.True )
            {
                frames.Add( values );
            }
        }

        return frames;
    }

    /// <summary>
    /// The settle after each run's gesture, kept apart from its fast transient frames: one maximum per run that painted a settle
    /// frame, and their median, so runs with different sample counts are not pooled.
    /// </summary>
    internal static JsonObject SettleStatistics( IReadOnlyList<JsonNode?> values )
    {
        var maxima = values
            .Select( value => value?[ToolingTokens.ProtocolNames.SettleWindow]?[ToolingTokens.ProtocolNames.RenderTimes] )
            .Where( times => times?[ToolingTokens.PropertyNames.Samples] is { } samples && OverlayValidation.Number( samples ) > 0 )
            .Select( times => OverlayValidation.Number( times![ToolingTokens.ProtocolNames.MaxMs] ) )
            .ToArray( );

        return new JsonObject
        {
            [ProtocolNames.MaximumMsPerRun] = new JsonArray( [.. maxima.Select( maximum => JsonValue.Create( maximum ) )] ),
            [ProtocolNames.MedianMaximumMs] = maxima.Length > 0 ? TraceStatistics.Median( maxima ) : null,
            [ProtocolNames.MeasuredRuns] = maxima.Length,
            [ProtocolNames.NoSettleFrameRuns] = values.Count - maxima.Length
        };
    }

    private static JsonObject Evidence( IReadOnlyList<IReadOnlyDictionary<string, string>> frames )
    {
        var paths = new JsonObject( );
        foreach ( var frame in frames )
        {
            paths[frame[PropertyNames.Path]] = (paths[frame[PropertyNames.Path]]
                                                    ?.GetValue<int>( ) ??
                                                0) +
                                               1;
        }

        return new JsonObject
        {
            [PropertyNames.Frames] = frames.Count,
            [PropertyNames.Paths] = paths,
            [ProtocolNames.AllCachedFramesBanded] =
                frames.Count > 0 &&
                frames.All( frame =>
                    frame[PropertyNames.Path] is ProtocolNames.CachedBands or ProtocolNames.Ratio1Blit &&
                    int.Parse( frame[PropertyNames.Bands], CultureInfo.InvariantCulture ) >= 2 ),
            [ProtocolNames.AllDamageInsideTarget] =
                frames.Count > 0 &&
                frames.All( frame =>
                    double.Parse( frame[ProtocolNames.DamageArea], CultureInfo.InvariantCulture ) <=
                    double.Parse( frame[ProtocolNames.TargetArea], CultureInfo.InvariantCulture ) ),
            [ProtocolNames.ClampedFrames] = frames.Count( frame => frame[PropertyNames.Clamped] == TokenNames.True ),
            [ProtocolNames.FrozenReadyFrames] = frames.Count( frame => frame[PropertyNames.PropertyNamesFrozen] == ConfigTokens.TokenNames.Ready )
        };
    }

    /// <summary>The medians over runs of one shape count and mode, gated against the zoom budget.</summary>
    private static JsonObject Group( JsonArray measured, int count, string mode )
    {
        var values = measured
            .Where( run => run![ToolingTokens.PropertyNames.Shapes]!.GetValue<int>( ) == count &&
                           run[ToolingTokens.PropertyNames.Mode]!.GetValue<string>( ) == mode )
            .ToArray( );

        double P95( JsonNode run, string gesture ) =>
            OverlayValidation.Number(
                run[ToolingTokens.PropertyNames.Gestures]![gesture]![ToolingTokens.ProtocolNames.TransientRenderTimes]![ToolingTokens.ProtocolNames.P95Ms] );

        var zoom = TraceStatistics.Median( values.Select( run => P95( run!, "zoom" ) ) );
        var pan = TraceStatistics.Median( values.Select( run => P95( run!, "pan" ) ) );
        var route = values.All( run =>
            run![PropertyNames.Diagnostics]![PropertyNames.PropertyNamesZoom]![ProtocolNames.AllCachedFramesBanded]!.GetValue<bool>( ) &&
            run[PropertyNames.Diagnostics]![PropertyNames.PropertyNamesZoom]![ProtocolNames.AllDamageInsideTarget]!.GetValue<bool>( ) );

        var settle = new JsonObject( );
        foreach ( var gesture in Gestures )
        {
            settle[gesture] = SettleStatistics( [.. values.Select( run => run![ToolingTokens.PropertyNames.Gestures]![gesture] )] );
        }

        return new JsonObject
        {
            [ToolingTokens.PropertyNames.Shapes] = count,
            [ToolingTokens.PropertyNames.Mode] = mode,
            [ProtocolNames.ZoomP95Ms] = zoom,
            [ProtocolNames.PanP95Ms] = pan,
            [ProtocolNames.ZoomBudgetMs] = ZoomBudget,
            [ProtocolNames.BandsAndClampingPass] = route,
            [ProtocolNames.ZoomPass] = zoom <= ZoomBudget && route,
            [PropertyNames.Settle] = settle
        };
    }

    /// <summary>The binary's provenance; a negative control may measure an older build, identified by its own revision and hash.</summary>
    private static async Task<JsonObject> Provenance( string root, string binary, CancellationToken cancellation )
    {
        var version = await ToolProcess
            .Run( binary, [CliOptions.Version], timeout: TimeSpan.FromSeconds( 10 ), cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( version.ExitCode == 0, "The application did not report its version: " + version.Error );
        var revision = version
            .Output.Trim( )
            .Split( '+' )[^1];

        var head = await MeasurementProvenance
            .Revision( root, cancellation )
            .ConfigureAwait( false );

        if ( revision == head )
        {
            return await MeasurementProvenance
                .Metadata( root, binary, cancellation )
                .ConfigureAwait( false );
        }

        var provenance = await MeasurementProvenance
            .BinaryIdentity( binary, revision, cancellation )
            .ConfigureAwait( false );

        provenance[ToolingTokens.ProtocolNames.RewriteCommit] = revision;
        provenance[ProtocolNames.CheckoutCommit] = head;
        provenance[ToolingTokens.ProtocolNames.BinarySha256] = MeasurementProvenance.HashFile( binary );
        provenance[ToolingTokens.ProtocolNames.MeasurementHarnessSha256] = MeasurementProvenance.HarnessHashes( root );
        provenance[ToolingTokens.ProtocolNames.MachineBefore] = MachinePressure.Sample( );

        return provenance;
    }

    /// <summary>The finished toolbar centred at the top, where status chrome changes while the view zooms.</summary>
    private static JsonObject Toolbar( ) => new( )
    {
        [ToolingTokens.PropertyNames.Layout] = "Regular",
        [ToolingTokens.PropertyNames.PositionX] = 0.5,
        [ToolingTokens.PropertyNames.PositionY] = 0,
        [ToolingTokens.PropertyNames.RememberState] = false,
        [ToolingTokens.PropertyNames.QuickColors] = true,
        [ToolingTokens.PropertyNames.Presets] = true
    };

    private static JsonObject Json( IReadOnlyDictionary<string, string> frame ) =>
        new( frame.Select( pair => KeyValuePair.Create( pair.Key, ( JsonNode? ) pair.Value ) ) );

    private static Dictionary<string, string> Inherited( ) => Environment
        .GetEnvironmentVariables( )
        .Cast<DictionaryEntry>( )
        .ToDictionary( entry => ( string ) entry.Key, entry => ( string ) entry.Value!, StringComparer.Ordinal );
}
