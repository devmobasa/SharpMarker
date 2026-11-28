using System.Globalization;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Validation;

/// <summary>
/// The live acceptance scenarios in one owned compositor: real keyboard and pointer input, a full-frame comparison of the live screen with the
/// application's own reference render after almost every step, and document assertions on the snapshot's session. It covers
/// recovery notices, every drawing tool, selection edits, panels, scenes, zoom and pan, an input method, a live configuration
/// reload and a restart that restores the same screen.
/// </summary>
internal sealed partial class LiveScenarios
{
    private static readonly (string Label, string Kind)[] Kinds =
    [
        ("Pen tool", "stroke"), ("Highlighter tool", "stroke"),
        ("Line tool", "line"), ("Arrow tool", "arrow"), ("Rectangle tool", "rectangle"), ("Ellipse tool", "ellipse"),
        ("Callout tool", "callout")
    ];

    private readonly OwnedOverlay _overlay;

    private readonly string _diagnostics;

    private readonly string _session;

    private readonly JsonArray _receipts = [];

    private readonly CancellationToken _cancellation;

    private OverlayApp _app = null!;

    private string _selected = "";

    private int _counter;

    private LiveScenarios( OwnedOverlay overlay, string diagnostics, CancellationToken cancellation )
    {
        _overlay = overlay;
        _diagnostics = diagnostics;
        _session = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.AcceptanceWayscriber );
        _cancellation = cancellation;
    }

    /// <summary>Runs every scenario in order, writes acceptance/result.json and returns how many scenario receipts it holds.</summary>
    public static async Task<int> Run( ProofOptions options, string diagnostics, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, "acceptance", 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var scenarios = new LiveScenarios( overlay, diagnostics, cancellation );
        overlay.Config( ProtocolNames.AcceptanceJson, OverlayValidation.Settings( 1 ) );
        await scenarios
            .Recovery( )
            .ConfigureAwait( false );

        await scenarios
            .DrawShapes( )
            .ConfigureAwait( false );

        var redone = await scenarios
            .EditSelection( )
            .ConfigureAwait( false );

        await scenarios
            .Properties( redone )
            .ConfigureAwait( false );

        await scenarios
            .Panels( )
            .ConfigureAwait( false );

        await scenarios
            .Scenes( )
            .ConfigureAwait( false );

        await scenarios
            .ViewGestures( )
            .ConfigureAwait( false );

        var committed = await scenarios
            .InputMethod( )
            .ConfigureAwait( false );

        await scenarios
            .ConfigReload( committed )
            .ConfigureAwait( false );

        await scenarios
            .Restart( )
            .ConfigureAwait( false );

        OverlayValidation.Write( Path.Combine( overlay.Output, ToolingTokens.PathNames.ResultJson ),
            new JsonObject
            {
                [PropertyNames.Scenarios] = scenarios._receipts,
                [ToolingTokens.ProtocolNames.PhysicalDisplay] = false,
                [PropertyNames.Channels] = "RGBA",
                [ProtocolNames.MaskedRegions] = new JsonArray( ),
                [PropertyNames.Input] = "real compositor keyboard and pointer",
                [ToolingTokens.PropertyNames.Application] = "ActiveApplication (diagnostics-only read receipts)"
            } );

        return scenarios._receipts.Count;
    }

    /// <summary>Three seeded recovery copies are announced; expiry leaves them unacknowledged and dismissal keeps the files.</summary>
    private async Task Recovery( )
    {
        var recoveries = new List<string>( );
        for ( var index = 0; index < 3; index++ )
        {
            var recovery = Path.Combine( Path.GetDirectoryName( _session )!, PathNames.AcceptanceRecovery +
                                                                             Guid
                                                                                 .NewGuid( )
                                                                                 .ToString( ConfigTokens.GuidFormats.Compact ) +
                                                                             PathNames.SessionExtension );

            await _overlay
                .Seed( recovery, 0, 1280, 720, _cancellation )
                .ConfigureAwait( false );

            recoveries.Add( recovery );
        }

        _app = await _overlay
            .Launch( "application", Arguments( mode: true ), application: _diagnostics, cancellation: _cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => _app.Log.Contains( "Found 3 independent shutdown recovery sessions", StringComparison.Ordinal ), _app.Process,
                "Recovery announcement", cancellation: _cancellation )
            .ConfigureAwait( false );

        var notice = (await Snapshot( "recovery-count" )
                .ConfigureAwait( false ))
            .Nodes( PropertyNames.RecoveriesDismiss )
            .FirstOrDefault( );

        Proof.Require( notice?[PropertyNames.Label]
                           ?.GetValue<string>( )
                           .Contains( "3 recovery copies", StringComparison.Ordinal ) ==
                       true, "The recovery notice must count 3 recovery copies" );

        await Task
            .Delay( 6200, _cancellation )
            .ConfigureAwait( false );

        Proof.Require( recoveries.All( path => !File.Exists( path + PathNames.Seen ) ), "Expiry must not acknowledge copies" );
        Proof.Require( (await Snapshot( "recovery-after-expiry" )
                .ConfigureAwait( false ))
            .Nodes( PropertyNames.RecoveriesDismiss )
            .Any( ), "The recovery notice must outlast its expiry until it is dismissed" );

        var (x, y) = OwnedOverlay.Center( notice! );
        await Pointer( $"click {x} {y}" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => recoveries.All( path => File.Exists( path + PathNames.Seen ) ), _app.Process, "Acknowledged recovery copies",
                cancellation: _cancellation )
            .ConfigureAwait( false );

        Proof.Require( recoveries.All( File.Exists ), "Dismissal must retain recovery files" );
        _receipts.Add( new JsonObject
        {
            [PropertyNames.Scenario] = ProtocolNames.RecoveryDismiss,
            [PropertyNames.Count] = 3,
            [ProtocolNames.ExpiryDoesNotAcknowledge] = true,
            [ProtocolNames.ExplicitDismissAcknowledgesExactCount] = true,
            [ProtocolNames.CopiesRetained] = true
        } );
    }

    /// <summary>Every drawing tool, chosen through the real palette, draws its kind of shape; then text is typed.</summary>
    private async Task DrawShapes( )
    {
        await Pointer( "click 1100 600 right\nwarp 2 680" )
            .ConfigureAwait( false );

        await _overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        for ( var index = 0; index < Kinds.Length; index++ )
        {
            var (label, kind) = Kinds[index];
            await Choose( label )
                .ConfigureAwait( false );

            var x = 180 + index % 4 * 250;
            var y = 220 + index / 4 * 200;
            await Pointer( $"drag {x} {y} {x + 100} {y + 80} 20\nwarp 2 680" )
                .ConfigureAwait( false );

            var shapes = Shapes( await Snapshot( "draw-" +
                                                 label
                                                     .Split( ' ' )[0]
                                                     .ToLowerInvariant( ) )
                .ConfigureAwait( false ) );

            Proof.Require( shapes.Count == index + 1 &&
                           shapes[^1]?[PropertyNames.Type]
                               ?.GetValue<string>( ) ==
                           kind, $"{label} must draw one {kind}" );
        }

        await Choose( "Text tool" )
            .ConfigureAwait( false );

        await Pointer( "click 850 440" )
            .ConfigureAwait( false );

        await _overlay
            .Type( "Basic café text" )
            .ConfigureAwait( false );

        await _overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await Pointer( "warp 2 680" )
            .ConfigureAwait( false );

        var text = await Snapshot( "text" )
            .ConfigureAwait( false );

        Proof.Require( Shapes( text )[^1]?[PropertyNames.Type]
                           ?.GetValue<string>( ) ==
                       TokenNames.Text, "The Text tool must add a text shape" );

        Proof.Require( OverlayValidation.HasText( text.Session, "Basic café text" ), "The typed text must be in the document" );
    }

    /// <summary>Selects, moves, resizes, nudges, duplicates, deletes, undoes and redoes with real input; returns the redone state.</summary>
    private async Task<AppSnapshot> EditSelection( )
    {
        await _overlay
            .Type( "v" )
            .ConfigureAwait( false );

        await Pointer( "click 450 240\nwarp 2 680" )
            .ConfigureAwait( false );

        var selection = await Snapshot( "select" )
            .ConfigureAwait( false );

        var chosen = selection.State[PropertyNames.Selection]!.AsArray( );
        Proof.Require( chosen.Count == 1, "A click must select exactly one shape" );
        _selected = chosen[0]!.GetValue<string>( );
        var original = Placement( selection );
        await Pointer( "drag 450 240 500 270 20\nwarp 2 680" )
            .ConfigureAwait( false );

        var moved = Placement( await Snapshot( "move" )
            .ConfigureAwait( false ) );

        Proof.Require( moved.X == original.X + 50 && moved.Y == original.Y + 30, $"A real drag must move the selection by (50, 30): {moved}" );
        var resizeStart = await Snapshot( "resize-before", compare: false )
            .ConfigureAwait( false );

        var (x, y) = OwnedOverlay.Center( resizeStart
            .Nodes( PropertyNames.SelectionSe )
            .First( ) );

        await Pointer( $"drag {x} {y} {x + 40} {y + 20} 20\nwarp 2 680" )
            .ConfigureAwait( false );

        var resized = await Snapshot( "resize" )
            .ConfigureAwait( false );

        LiveGeometry.CheckStrokeResize( resizeStart.Session, resized.Session, _selected, 140, 112 );
        await _overlay
            .Key( CliOptions.P, "Right", CliOptions.S, "800", CliOptions.CliOptionsP, "Right" )
            .ConfigureAwait( false );

        var nudged = await Snapshot( "held-nudge" )
            .ConfigureAwait( false );

        Proof.Require( Placement( nudged )
                           .X >
                       moved.X + 1 &&
                       UndoSteps( nudged ) == UndoSteps( resized ) + 1, "A held arrow key must nudge repeatedly as one undo step" );

        var identities = Ids( nudged );
        await _overlay
            .Chord( PropertyNames.D, "ctrl" )
            .ConfigureAwait( false );

        var duplicate = await Snapshot( "duplicate" )
            .ConfigureAwait( false );

        Proof.Require( Ids( duplicate )
                           .Except( identities )
                           .Count( ) ==
                       1, "Duplicate must have a fresh identity" );

        Proof.Require( Shapes( duplicate )
                           .Count ==
                       9, "Duplicate must add one shape" );

        await _overlay
            .Press( ConfigTokens.PropertyNames.Delete )
            .ConfigureAwait( false );

        Proof.Require( Shapes( await Snapshot( "delete" )
                               .ConfigureAwait( false ) )
                           .Count ==
                       8, "Delete must remove the duplicate" );

        await _overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        Proof.Require( Shapes( await Snapshot( "undo" )
                               .ConfigureAwait( false ) )
                           .Count ==
                       9, "Undo must restore the deleted shape" );

        await _overlay
            .Chord( PropertyNames.Z, "ctrl", "shift" )
            .ConfigureAwait( false );

        var redone = await Snapshot( "redo" )
            .ConfigureAwait( false );

        Proof.Require( Shapes( redone )
                           .Count ==
                       8, "Redo must delete it again" );

        return redone;
    }

    /// <summary>Shift+F10 opens the selected stroke's properties, and a click on the width row changes its width.</summary>
    private async Task Properties( AppSnapshot redone )
    {
        var current = Shape( redone, _selected );
        var placement = Placement( redone );
        await Pointer( $"click {Math.Round( placement.X + 10 )} {Math.Round( placement.Y + 7 )}\nwarp 2 680" )
            .ConfigureAwait( false );

        await _overlay
            .Chord( PropertyNames.F10, "shift" )
            .ConfigureAwait( false );

        var properties = await Snapshot( "properties" )
            .ConfigureAwait( false );

        Proof.Require( properties
            .Ui.OfType<JsonObject>( )
            .Any( node => node[PropertyNames.Key]
                              ?.GetValue<string>( )
                              .StartsWith( ProtocolNames.Properties, StringComparison.Ordinal ) ==
                          true ), "Shift+F10 must open the properties panel" );

        var row = properties
            .Nodes( PropertyNames.PropertiesWidth )
            .First( );

        // The row reads label, slider, value; a click near the right end of the slider track sets a wider stroke.
        var x = Math.Round( Number( row, "Right" ) - 60 );
        var y = Math.Round( (Number( row, "Top" ) + Number( row, "Bottom" )) / 2 );
        await Pointer( $"click {x} {y}\nwarp 2 680" )
            .ConfigureAwait( false );

        var edited = await Snapshot( "properties-edit" )
            .ConfigureAwait( false );

        Proof.Require(
            !JsonNode.DeepEquals( Shape( edited, _selected )[ToolingTokens.PropertyNames.Style]![PropertyNames.Width],
                current[ToolingTokens.PropertyNames.Style]![PropertyNames.Width] ), "The width row must change the stroke width" );

        await _overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );
    }

    /// <summary>
    /// Takes a snapshot named by its position and label; unless told otherwise, the live screen must equal its reference render in
    /// every RGBA channel of the full frame.
    /// </summary>
    private async Task<AppSnapshot> Snapshot( string label, bool compare = true )
    {
        _counter++;
        var prefix = _counter.ToString( ValueFormats.Value00, CultureInfo.InvariantCulture ) + "-" + label;
        var snapshot = await _app
            .Snapshot( prefix + StorageNames.Png, _cancellation )
            .ConfigureAwait( false );

        if ( !compare )
        {
            return snapshot;
        }

        await Task
            .Delay( 80, _cancellation )
            .ConfigureAwait( false );

        var live = await _overlay
            .Screenshot( prefix + TokenNames.LivePng )
            .ConfigureAwait( false );

        using var reference = Png.Load( snapshot.Image );
        using var screen = Png.Load( live );
        var bounds = Png.DifferenceBounds( reference, screen );
        if ( bounds is not null )
        {
            Png.SaveDifference( reference, screen, Path.Combine( _overlay.Output, prefix + PathNames.PathNamesDifferencePng ) );
        }

        Proof.Require( bounds is null, $"{label}: live/reference difference {bounds}" );
        _receipts.Add( new JsonObject
        {
            [PropertyNames.Scenario] = label,
            [ProtocolNames.FullFrameEqual] = true,
            [ToolingTokens.PropertyNames.Shapes] = OverlayValidation
                .ShownScene( snapshot.Session )[ToolingTokens.PropertyNames.Shapes]!.AsArray( )
                .Count
        } );

        return snapshot;
    }

    /// <summary>Finds a command through the real palette and clicks its row, so every command used is reachable there.</summary>
    private async Task Choose( string label )
    {
        await _overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await _overlay
            .Type( label )
            .ConfigureAwait( false );

        var query = await Snapshot( "palette-query", compare: false )
            .ConfigureAwait( false );

        var row = query
            .Nodes( PropertyNames.PaletteRow )
            .FirstOrDefault( node => node[PropertyNames.Label]
                                         ?.GetValue<string>( )
                                         .Split( "  " )[0] ==
                                     label );

        Proof.Require( row is not null, "Command is not reachable through the real palette: " + label );
        var (x, y) = OwnedOverlay.Center( row! );
        await Pointer( $"click {x} {y}\nwarp 2 680" )
            .ConfigureAwait( false );
    }

    private Task Pointer( string script ) => _overlay.Gesture( script, cancellation: _cancellation );

    private string[] Arguments( bool mode ) => mode
        ?
        [
            CliOptions.Active, CliOptions.Mode, "whiteboard", CliOptions.Session, _session, CliOptions.Config,
            _overlay.Private( ConfigTokens.EnvironmentNames.XDGCONFIGHOME, ProtocolNames.AcceptanceJson )
        ]
        :
        [
            CliOptions.Active, CliOptions.Session, _session, CliOptions.Config,
            _overlay.Private( ConfigTokens.EnvironmentNames.XDGCONFIGHOME, ProtocolNames.AcceptanceJson )
        ];

    /// <summary>The active scene's shape records.</summary>
    private static JsonArray Shapes( AppSnapshot snapshot ) => snapshot.ActiveScene[ToolingTokens.PropertyNames.Shapes]!.AsArray( );

    private static JsonObject Shape( AppSnapshot snapshot, string id ) =>
        Shapes( snapshot )
            .OfType<JsonObject>( )
            .First( shape => shape[PropertyNames.Id]
                                 ?.GetValue<string>( ) ==
                             id );

    private (double X, double Y) Placement( AppSnapshot snapshot )
    {
        var placement = Shape( snapshot, _selected )[ToolingTokens.PropertyNames.Placement]!;

        return (placement[ToolingTokens.PropertyNames.X]!.GetValue<double>( ), placement[ToolingTokens.PropertyNames.Y]!.GetValue<double>( ));
    }

    private static HashSet<string> Ids( AppSnapshot snapshot ) =>
    [
        .. Shapes( snapshot )
            .Select( shape => shape![PropertyNames.Id]!.GetValue<string>( ) )
    ];

    private static int UndoSteps( AppSnapshot snapshot ) => snapshot.State[PropertyNames.UndoSteps]!.GetValue<int>( );

    private static double Number( JsonNode node, string name ) => node[name]!.GetValue<double>( );
}
