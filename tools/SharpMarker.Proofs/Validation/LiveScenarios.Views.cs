using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Validation;

/// <summary>The panel, scene, view, input-method, reload and restart scenarios.</summary>
internal sealed partial class LiveScenarios
{
    /// <summary>The context menu and palette open; the toolbar moves by its grip and its width slider changes the width.</summary>
    private async Task Panels( )
    {
        // Open a menu on empty canvas; it must contain actionable rows and separators.
        await Pointer( "move 1100 600\ndown right\nup right\nwarp 2 680" )
            .ConfigureAwait( false );

        Proof.Require( (await Snapshot( "menu" )
                .ConfigureAwait( false ))
            .Nodes( PropertyNames.MenuRow )
            .Any( ), "A right click must open a menu with rows" );

        await _overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await _overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        Proof.Require( (await Snapshot( "palette" )
                .ConfigureAwait( false ))
            .Nodes( PropertyNames.PaletteQuery )
            .Any( ), "Ctrl+K must open the palette" );

        await _overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await Choose( "Pen tool" )
            .ConfigureAwait( false );

        var grip = (await Snapshot( "toolbar-before", compare: false )
                .ConfigureAwait( false ))
            .Nodes( PropertyNames.ToolbarGrip )
            .First( );

        var (x, y) = OwnedOverlay.Center( grip );
        await Pointer( $"drag {x} {y} {x + 40} {y + 70} 15\nwarp 2 680" )
            .ConfigureAwait( false );

        var dragged = await Snapshot( "toolbar-drag" )
            .ConfigureAwait( false );

        var moved = dragged
            .Nodes( PropertyNames.ToolbarGrip )
            .First( );

        Proof.Require( Number( moved, "Left" ) != Number( grip, "Left" ) && Number( moved, "Top" ) != Number( grip, "Top" ),
            "Dragging the grip must move the toolbar" );

        var width = dragged
            .Nodes( PropertyNames.ToolbarWidth )
            .First( );

        var sliderX = Math.Round( Number( width, "Left" ) + 35 );
        var sliderY = Math.Round( Number( width, "Bottom" ) - 14 );
        await Pointer( $"drag {sliderX} {sliderY} {sliderX + 40} {sliderY} 15\nwarp 2 680" )
            .ConfigureAwait( false );

        var slider = (await Snapshot( "slider" )
                .ConfigureAwait( false ))
            .Nodes( PropertyNames.ToolbarWidth )
            .First( );

        Proof.Require( !JsonNode.DeepEquals( slider[PropertyNames.Value], width[PropertyNames.Value] ), "Dragging the width slider must change its value" );
    }

    /// <summary>A new scene starts empty, the boards panel opens, backgrounds change and the previous scene keeps its shapes.</summary>
    private async Task Scenes( )
    {
        await Choose( "New page" )
            .ConfigureAwait( false );

        var created = await Snapshot( "new-scene" )
            .ConfigureAwait( false );

        var pages = created.Document[ToolingTokens.PropertyNames.Scenes]!
            .AsArray( )
            .Count( scene => scene?[PropertyNames.Board]
                                 ?.GetValue<string>( ) ==
                             TokenNames.Whiteboard );

        Proof.Require( pages == 2 &&
                       Shapes( created )
                           .Count ==
                       0, "New page must add an empty page to the whiteboard" );

        await _overlay
            .Press( PropertyNames.F3 )
            .ConfigureAwait( false );

        Proof.Require( (await Snapshot( "boards-panel" )
                .ConfigureAwait( false ))
            .Nodes( PropertyNames.BoardsCard )
            .Any( ), "F3 must show the pages in the boards panel" );

        await _overlay
            .Press( PropertyNames.F3 )
            .ConfigureAwait( false );

        await Choose( "Blackboard" )
            .ConfigureAwait( false );

        var board = await Snapshot( "blackboard" )
            .ConfigureAwait( false );

        Proof.Require( board
                           .ActiveScene[PropertyNames.Board]
                           ?.GetValue<string>( ) ==
                       TokenNames.Blackboard, "The blackboard command must open the blackboard" );

        // Back on the whiteboard, at the page it was left on, the page before it keeps its drawings.
        await Choose( "Whiteboard" )
            .ConfigureAwait( false );

        await Snapshot( "whiteboard" )
            .ConfigureAwait( false );

        await Choose( "Previous page" )
            .ConfigureAwait( false );

        Proof.Require( Shapes( await Snapshot( "scene-switch" )
                               .ConfigureAwait( false ) )
                           .Count ==
                       8, "The previous scene must keep its eight shapes" );
    }

    /// <summary>
    /// Zooms with the real shortcut, then holds a middle-button pan: the held frame must be transient and close to the settled one,
    /// with every entering strip painted, and the settled pan must be exactly the clamped drag distance.
    /// </summary>
    private async Task ViewGestures( )
    {
        await _overlay
            .Chord( PropertyNames.Equal, "ctrl", "alt" )
            .ConfigureAwait( false );

        await Task
            .Delay( 200, _cancellation )
            .ConfigureAwait( false );

        var zoomed = (await Snapshot( "zoom-settled" )
            .ConfigureAwait( false )).State;

        Proof.Require( zoomed[PropertyNames.Viewport]![PropertyNames.Zoom]!.GetValue<double>( ) > 1 && !zoomed[PropertyNames.Transient]!.GetValue<bool>( ),
            "Zoom must enlarge and settle" );

        var start = zoomed[PropertyNames.Viewport]![PropertyNames.Pan]!;
        try
        {
            await _overlay
                .Point( "warp 700 500\nsleep 150\ndown middle\nsleep 100\nmove 660 470", _cancellation )
                .ConfigureAwait( false );

            await Task
                .Delay( 100, _cancellation )
                .ConfigureAwait( false );

            var preview = (await Snapshot( "pan-transient", compare: false )
                .ConfigureAwait( false )).State;

            Proof.Require( preview[PropertyNames.Transient]!.GetValue<bool>( ), "A held pan must show a transient view" );
            await _overlay
                .Screenshot( ProtocolNames.PanTransientLivePng )
                .ConfigureAwait( false );
        }
        finally
        {
            await _overlay
                .Point( "up middle\nwarp 2 680", _cancellation )
                .ConfigureAwait( false );
        }

        await Task
            .Delay( 200, _cancellation )
            .ConfigureAwait( false );

        var settled = await Snapshot( "pan-settled" )
            .ConfigureAwait( false );

        Proof.Require( !settled.State[PropertyNames.Transient]!.GetValue<bool>( ), "A released pan must settle" );
        var view = settled.State[PropertyNames.Viewport]!;
        foreach ( var (axis, dimension, delta) in new[] { ("X", "Width", 40), ("Y", "Height", 30) } )
        {
            var zoom = view[PropertyNames.Zoom]!.GetValue<double>( );
            var expected = Math.Max( -(zoom - 1) * view[PropertyNames.PropertyNamesSize]![dimension]!.GetValue<double>( ),
                Math.Min( 0, start[axis]!.GetValue<double>( ) - delta ) );

            var actual = view[PropertyNames.Pan]![axis]!.GetValue<double>( );
            Proof.Require( Math.Abs( actual - expected ) <= 0.0001, $"Pan {axis} settled at {actual}, expected {expected}: {view.ToJsonString( )}" );
        }

        using var sharp = Png.Load( settled.Image );
        using var held = Png.Load( Path.Combine( _overlay.Output, PathNames.PanTransientLivePng ) );
        var errors = LiveGeometry.CheckTransientPan( held, sharp, -40, -30 );
        _receipts.Add( new JsonObject
        {
            [PropertyNames.Scenario] = ProtocolNames.TransientPan,
            [ProtocolNames.MeanRgbaError] = errors[ProtocolNames.MeanRgbaError]!.DeepClone( ),
            [ProtocolNames.EnteringStripMaxChannelError] = errors[ProtocolNames.EnteringStripMaxChannelError]!.DeepClone( ),
            [ProtocolNames.FullFrameApproximate] = true
        } );
    }

    /// <summary>A real input-method-v2 client commits text; the compositor forwards it over text-input-v3.</summary>
    private async Task<AppSnapshot> InputMethod( )
    {
        var binary = await HelperBuilder
            .Build( _overlay.Options.Root, Path.Combine( _overlay.Output, PathNames.Ime ), HelperKind.Ime, _cancellation )
            .ConfigureAwait( false );

        var ime = _overlay.Spawn( [binary], "ime", new Dictionary<string, string> { [EnvironmentNames.WAYSCRIBEROWNEDPROBE] = "1" }, input: true );
        await OwnedOverlay
            .Wait( ( ) => _overlay
                .Trace( "ime" )
                .Contains( "ready", StringComparison.Ordinal ), ime, "Input method client", cancellation: _cancellation )
            .ConfigureAwait( false );

        await Choose( "Text tool" )
            .ConfigureAwait( false );

        await Pointer( "click 1000 570" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => _overlay
                .Trace( "ime" )
                .TrimEnd( )
                .Split( '\n' )[^1]
                .EndsWith( " active", StringComparison.Ordinal ), ime, "Input method activation", cancellation: _cancellation )
            .ConfigureAwait( false );

        await Send( ime, "入力 café\n" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => _overlay
                .Trace( "ime" )
                .Contains( "committed", StringComparison.Ordinal ), ime, "Input method commit", cancellation: _cancellation )
            .ConfigureAwait( false );

        await _overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await Pointer( "warp 2 680" )
            .ConfigureAwait( false );

        var committed = await Snapshot( "input-method-commit" )
            .ConfigureAwait( false );

        Proof.Require( OverlayValidation.HasText( committed.Session, "入力 café" ), "The input method's text must be committed to the document" );
        await Send( ime, "quit\n" )
            .ConfigureAwait( false );

        await ime
            .WaitForExitAsync( _cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), _cancellation )
            .ConfigureAwait( false );

        Proof.Require( ime.ExitCode == 0, $"The input method client exited with {ime.ExitCode}" );

        return committed;
    }

    /// <summary>A changed configuration file reaches the running application and its saved session.</summary>
    private async Task ConfigReload( AppSnapshot committed )
    {
        var before = committed.Session[PropertyNames.Tools]![PropertyNames.Text]![PropertyNames.Size]!.GetValue<double>( );
        _overlay.Config( ProtocolNames.AcceptanceJson, OverlayValidation.Settings( 1, 31 ) );
        await OwnedOverlay
            .Wait( ( ) => FontSize( OverlayValidation.TryRead( _session ) ) == 31, _app.Process, "Saved reloaded font size", cancellation: _cancellation )
            .ConfigureAwait( false );

        var reloaded = await Snapshot( "live-config-reload" )
            .ConfigureAwait( false );

        Proof.Require( before != 31 && FontSize( reloaded.Session ) == 31, "Shipped application must apply changed config defaults" );
        _receipts.Add( new JsonObject
        {
            [PropertyNames.Scenario] = ProtocolNames.LiveConfigReload,
            [ProtocolNames.FontBefore] = before,
            [ProtocolNames.FontAfter] = 31
        } );
    }

    /// <summary>
    /// A restart without --mode restores the document, history and tools, shows the same screen as before it closed, and keeps the
    /// session's identity when it is edited.
    /// </summary>
    private async Task Restart( )
    {
        // The toolbar's Shapes button shows the shape tool chosen last only while the application runs, so the screen compared
        // after the restart needs it back at its default, the rectangle, with the pen still the current tool.
        await Choose( "Rectangle tool" )
            .ConfigureAwait( false );

        await Choose( "Pen tool" )
            .ConfigureAwait( false );

        await Choose( "Reset zoom" )
            .ConfigureAwait( false );

        await Pointer( "warp 2 680" )
            .ConfigureAwait( false );

        // Let informational notices expire before comparing restored chrome.
        await Task
            .Delay( 5200, _cancellation )
            .ConfigureAwait( false );

        var closing = await Snapshot( "pre-close" )
            .ConfigureAwait( false );

        await SavedDocument( closing )
            .ConfigureAwait( false );

        await _app
            .Stop( HarnessSignal.Terminate, 10 )
            .ConfigureAwait( false );

        var saved = OverlayValidation.Read( _session );
        _overlay.Config( ProtocolNames.AcceptanceJson, OverlayValidation.Settings( 1, 42 ) );
        _app = await _overlay
            .Launch( "restart", Arguments( mode: false ), application: _diagnostics, cancellation: _cancellation )
            .ConfigureAwait( false );

        await Pointer( "warp 2 680" )
            .ConfigureAwait( false );

        var restored = await Snapshot( "restored" )
            .ConfigureAwait( false );

        foreach ( var field in new[] { "document", "history", "tools" } )
        {
            Proof.Require( JsonNode.DeepEquals( restored.Session[field], saved[field] ), "Restart did not restore " + field );
        }

        Proof.Require( SameScreen( Path.ChangeExtension( restored.Image, null ) + "-live.png", closing.Image ),
            "Restored screen must equal the pre-close screen" );

        await Choose( "Pen tool" )
            .ConfigureAwait( false );

        await Pointer( "drag 1050 200 1120 250 10\nwarp 2 680" )
            .ConfigureAwait( false );

        var edited = await Snapshot( "restored-edited" )
            .ConfigureAwait( false );

        Proof.Require( Shapes( edited )
                           .Count ==
                       Shapes( restored )
                           .Count +
                       1, "Drawing after the restart must add one shape" );

        await SavedDocument( edited )
            .ConfigureAwait( false );

        await _app
            .Stop( HarnessSignal.Terminate, 10 )
            .ConfigureAwait( false );

        Proof.Require( JsonNode.DeepEquals( OverlayValidation
                .Read( _session )[PropertyNames.Info]?[PropertyNames.Id], saved[PropertyNames.Info]?[PropertyNames.Id] ),
            "Editing a restored session must retain its identity" );

        _receipts.Add( new JsonObject
        {
            [PropertyNames.Scenario] = "restart",
            [ProtocolNames.ScenesHistoryToolsRestored] = true,
            [ProtocolNames.ScreenEqual] = true,
            [ProtocolNames.EditedSameIdentity] = true
        } );
    }

    /// <summary>Waits until autosave has written the snapshot's document.</summary>
    private Task SavedDocument( AppSnapshot snapshot ) =>
        OwnedOverlay.Wait(
            ( ) => OverlayValidation.TryRead( _session ) is { } stored &&
                   JsonNode.DeepEquals( stored[ToolingTokens.PropertyNames.Document], snapshot.Document ), _app.Process, "Autosaved document",
            cancellation: _cancellation );

    private static bool SameScreen( string live, string reference )
    {
        using var actual = Png.Load( live );
        using var expected = Png.Load( reference );

        return Png.DifferenceBounds( actual, expected ) is null;
    }

    private static double? FontSize( JsonObject? session ) => session?[PropertyNames.Tools]?[PropertyNames.Text]?[PropertyNames.Size]
        ?.GetValue<double>( );

    private async Task Send( Process helper, string line )
    {
        var bytes = Encoding.UTF8.GetBytes( line );
        await helper
            .StandardInput.BaseStream.WriteAsync( bytes, _cancellation )
            .ConfigureAwait( false );

        await helper
            .StandardInput.BaseStream.FlushAsync( _cancellation )
            .ConfigureAwait( false );
    }
}
