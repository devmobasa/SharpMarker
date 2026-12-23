using System.Diagnostics;
using System.Text.Json.Nodes;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// A freeze of every monitor, each into a tile of its own, that follows the toolbar. TEST and SECOND side by side, with an image of four
/// coloured quadrants floating on SECOND only. The showing opens on TEST, and Freeze screen there freezes SECOND too: once the image
/// viewer has gone, SECOND still shows its quadrants from its tile. The toolbar follows the pointer to SECOND and back, the freeze with it,
/// and SECOND keeps its frozen image throughout; a blur drawn there blurs those frozen pixels rather than showing its placeholder. Going
/// live then shows SECOND's desktop without the image, so what showed before was the tile. Freeze this monitor on TEST then leaves SECOND
/// live and the toolbar on TEST, until a blur on SECOND freezes SECOND too while TEST keeps the moment it froze at, without an image that
/// opened on its desktop since.
/// </summary>
internal static partial class MonitorFreeze
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.MonitorFreeze,
        "Freeze every monitor into its own tile, blur on a monitor away from the toolbar, and freeze one monitor alone.", [ProofOptions.AppOption], [], [],
        Run );

    private const int Width = 960;

    private const int Height = 540;

    private const int LayoutWidth = 1960;

    /// <summary>Where SECOND sits in the layout.</summary>
    private const int SecondLeft = 1000;

    /// <summary>How long the pointer rests on a monitor, past the half second after which the toolbar follows it.</summary>
    private const int RestMs = 900;

    /// <summary>What the image viewer's window takes to leave SECOND's desktop, and a frame to show it.</summary>
    private const int SettleMs = 600;

    /// <summary>The monitors a freeze of every monitor holds a tile of: TEST and SECOND.</summary>
    private const int FrozenMonitors = 2;

    /// <summary>The image's place on SECOND, in SECOND's own coordinates, as the window rule floats it.</summary>
    private static readonly SKRectI Pattern = SKRectI.Create( 100, 50, 400, 300 );

    /// <summary>A point in the image's red quadrant, away from its dark corner mark, where the frozen tile is checked.</summary>
    private static readonly SKPointI RedPoint = new( Pattern.Left + 60, Pattern.Top + 130 );

    /// <summary>The blur's drag on SECOND, within the red quadrant and below the toolbar that follows there, in SECOND's own coordinates.</summary>
    private static readonly SKRectI Blur = SKRectI.Create( Pattern.Left + 120, Pattern.Top + 50, 60, 90 );

    /// <summary>The second blur's drag on SECOND, in the red quadrant away from the first blur and from <see cref="RedPoint"/>.</summary>
    private static readonly SKRectI SecondBlur = SKRectI.Create( Pattern.Left + 20, Pattern.Top + 10, 60, 60 );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, Width, Height, cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps
            .AddSecond( overlay, "mode=\"960x540@60\",position=\"1000x0\",scale=1" )
            .ConfigureAwait( false );

        await overlay
            .PlacePattern( 1100, 50, 400, 300 )
            .ConfigureAwait( false );

        var viewer = await overlay
            .ShowPattern( cancellation, Pattern.Width, Pattern.Height )
            .ConfigureAwait( false );

        await overlay
            .Gesture( $"move 300 450\nsleep {RestMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var app = await Launch( overlay, cancellation )
            .ConfigureAwait( false );

        var tiled = await FrozenEverywhere( overlay, app, viewer, cancellation )
            .ConfigureAwait( false );

        var followed = await FreezeFollowsTo( overlay, app, overlay.SecondOutput, SecondLeft + 300, LocalNames.FollowedSecondPng, cancellation )
            .ConfigureAwait( false );

        var blurred = await BlursOnSecond( overlay, app, cancellation )
            .ConfigureAwait( false );

        var back = await FreezeFollowsTo( overlay, app, overlay.TestOutput, 300, LocalNames.BackSecondPng, cancellation )
            .ConfigureAwait( false );

        var live = await GoesLive( overlay, app, cancellation )
            .ConfigureAwait( false );

        var alone = await FreezesTestAlone( overlay, app, cancellation )
            .ConfigureAwait( false );

        var returned = await PassthroughReturns( overlay, app, cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.TileShown] = tiled,
            [LocalNames.FreezeFollowsTheToolbar] = followed && back,
            [LocalNames.BlurredOverTile] = blurred,
            [LocalNames.LiveWithoutImage] = live,
            [LocalNames.OneMonitorFrozen] = alone,
            [PassthroughReturnsName] = returned
        };
    }

    /// <summary>
    /// The pointer rests on a monitor, and the toolbar follows it there with every monitor still frozen: SECOND keeps showing the image whose
    /// viewer has gone, from its tile, whichever monitor has the toolbar.
    /// </summary>
    private static async Task<bool> FreezeFollowsTo( OwnedOverlay overlay, OverlayApp app, string output, int x, string name, CancellationToken cancellation )
    {
        await overlay
            .Gesture( $"move {x} 450\nsleep {RestMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == output && Tiles( snapshot ) == FrozenMonitors,
                "The toolbar on " + output + " with every monitor still frozen", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( SettleMs, cancellation )
            .ConfigureAwait( false );

        var red = await PixelOn( overlay, overlay.SecondOutput, name, RedPoint, cancellation )
            .ConfigureAwait( false );

        var frozen = IsRed( red );
        Proof.Require( frozen, $"SECOND must still show its frozen image with the toolbar on {output}, found {red}." );

        return frozen;
    }

    private static async Task<OverlayApp> Launch( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var config = overlay.Config( LocalNames.ConfigJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "transparent", [LocalNames.UseSeveralMonitors] = true },
                [PropertyNames.Toolbar] = new JsonObject { [PropertyNames.IdleFade] = false },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( LocalNames.Freezing, [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config],
                new Dictionary<string, string> { ["WAYLAND_DEBUG"] = "client" }, cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps.FocusDrawing( overlay, app, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( ( ) => MonitorSteps.MappedOn( overlay, [overlay.TestOutput, overlay.SecondOutput] ), app.Process, "Both monitors",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.TestOutput, "The showing opening on TEST",
                cancellation: cancellation )
            .ConfigureAwait( false );

        return app;
    }

    /// <summary>Freeze screen on TEST freezes SECOND into its tile, which keeps the image after its viewer has gone.</summary>
    private static async Task<bool> FrozenEverywhere( OwnedOverlay overlay, OverlayApp app, Process viewer, CancellationToken cancellation )
    {
        await overlay
            .Palette( "Freeze screen" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Tiles( snapshot ) == FrozenMonitors, "Every monitor frozen, each into a tile", cancellation: cancellation )
            .ConfigureAwait( false );

        viewer.Kill( );
        await viewer
            .WaitForExitAsync( cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( SettleMs, cancellation )
            .ConfigureAwait( false );

        var red = await PixelOn( overlay, overlay.SecondOutput, LocalNames.FrozenSecondPng, RedPoint, cancellation )
            .ConfigureAwait( false );

        var shown = IsRed( red );
        Proof.Require( shown, $"SECOND must show its frozen image after the viewer has gone, found {red}." );

        return shown;
    }

    /// <summary>A blur on SECOND, where the toolbar has followed the freeze, blurs SECOND's frozen pixels and needs no other freeze.</summary>
    private static async Task<bool> BlursOnSecond( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await Choose( overlay, LocalNames.Redaction, cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => CurrentTool( snapshot ) == LocalNames.Redaction, "The redaction tool chosen", cancellation: cancellation )
            .ConfigureAwait( false );

        await Choose( overlay, LocalNames.Blur, cancellation )
            .ConfigureAwait( false );

        var (left, top) = (SecondLeft + Blur.Left, Blur.Top);
        await overlay
            .Gesture( $"move {left} {top}\nsleep {RestMs}\ndown\nsleep 60\npath {left + 30},{top + 50} {Blur.Right + SecondLeft},{Blur.Bottom}\nsleep 150\nup",
                LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var drawn = await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "The blur on SECOND", cancellation: cancellation )
            .ConfigureAwait( false );

        var mode = SceneRecords.Geometry( drawn, SceneRecords.Records( drawn )[0] )[ToolingTokens.PropertyNames.Mode]
            ?.ToString( );

        var kept = mode == LocalNames.Blur && Tiles( drawn ) == FrozenMonitors && MonitorSteps.ActiveOutput( drawn ) == overlay.SecondOutput;
        var middle = new SKPointI( Blur.MidX, Blur.MidY );
        var blurred = await PixelOn( overlay, overlay.SecondOutput, LocalNames.BlurredSecondPng, middle, cancellation )
            .ConfigureAwait( false );

        var found = kept && IsRedDominant( blurred );
        Proof.Require( found, $"A blur ({mode}) on SECOND must blur its frozen red quadrant, found {blurred}, the toolbar and the tile kept." );

        return found;
    }

    /// <summary>Going live shows SECOND's desktop as it is now, without the image, so what showed before was its tile.</summary>
    private static async Task<bool> GoesLive( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Palette( "Go live" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.State[PropertyNames.Viewport]![PropertyNames.Frozen] is null, "The live desktop again",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( SettleMs, cancellation )
            .ConfigureAwait( false );

        var desktop = await PixelOn( overlay, overlay.SecondOutput, LocalNames.LiveSecondPng, RedPoint, cancellation )
            .ConfigureAwait( false );

        var gone = !IsRed( desktop );
        Proof.Require( gone, $"SECOND's live desktop must no longer show the image, found {desktop}." );

        return gone;
    }

    /// <summary>
    /// Freeze this monitor on TEST takes no tile of SECOND, which shows the image again, and the toolbar stays on TEST as the pointer rests on
    /// SECOND. The image then opens on TEST's live desktop too, under its freeze. A blur drawn on SECOND needs SECOND's pixels: every monitor
    /// freezes, TEST's tile keeping the asset and the moment it froze with alone, without the image, and SECOND shows its image from its new
    /// tile once its viewer has gone. Going live shows the image on TEST, so a fresh read of TEST would have had it.
    /// </summary>
    private static async Task<bool> FreezesTestAlone( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        var viewer = await overlay
            .ShowPattern( cancellation, Pattern.Width, Pattern.Height )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Freeze this monitor" )
            .ConfigureAwait( false );

        var frozenAlone = await app
            .SnapshotUntil( snapshot => FrozenAsset( snapshot ) is not null && Tiles( snapshot ) == 0, "TEST frozen alone", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .PlacePattern( 100, 50, 400, 300 )
            .ConfigureAwait( false );

        var underneath = await overlay
            .ShowPattern( cancellation, Pattern.Width, Pattern.Height )
            .ConfigureAwait( false );

        await RecordFocus( overlay, app, "after-underlay", cancellation ).ConfigureAwait( false );

        var (left, top) = (SecondLeft + SecondBlur.Left, SecondBlur.Top);
        await overlay
            .Gesture( $"move {left} {top}\nsleep {RestMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var rested = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        var (right, bottom) = (SecondLeft + SecondBlur.Right, SecondBlur.Bottom);
        var drag = $"move {left} {top}\nsleep 60\ndown\nsleep 60\npath {left + 30},{top + 30} {right},{bottom}\nsleep 150\nup";
        await overlay
            .Gesture( drag, LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var everywhere = await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 2 && Tiles( snapshot ) == FrozenMonitors, "Every monitor frozen for the blur on SECOND",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await RecordFocus( overlay, app, "after-expanding-freeze", cancellation ).ConfigureAwait( false );

        viewer.Kill( );
        await viewer
            .WaitForExitAsync( cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( SettleMs, cancellation )
            .ConfigureAwait( false );

        await RecordFocus( overlay, app, "after-viewer-closed", cancellation ).ConfigureAwait( false );
        var red = await PixelOn( overlay, overlay.SecondOutput, LocalNames.AloneSecondPng, RedPoint, cancellation )
            .ConfigureAwait( false );

        var frozenTest = await PixelOn( overlay, overlay.TestOutput, LocalNames.AloneTestPng, RedPoint, cancellation )
            .ConfigureAwait( false );

        var liveTest = await LiveTest( overlay, app, underneath, cancellation )
            .ConfigureAwait( false );

        var stayed = MonitorSteps.ActiveOutput( rested ) == overlay.TestOutput;
        var kept = TileAsset( everywhere, overlay.TestOutput ) == FrozenAsset( frozenAlone ) && !IsRed( frozenTest ) && IsRed( liveTest );
        var found = stayed && kept && IsRed( red );
        Proof.Require( found,
            $"Freeze this monitor: the toolbar stayed on TEST ({stayed}); TEST kept its moment ({frozenTest}, live {liveTest}, {kept}); SECOND froze: {red}." );

        return found;
    }

    /// <summary>Goes live and reads TEST, whose desktop now shows the image that opened under its freeze, then closes that image.</summary>
    private static async Task<SKColor> LiveTest( OwnedOverlay overlay, OverlayApp app, Process underneath, CancellationToken cancellation )
    {
        await overlay
            .Palette( "Go live" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => FrozenAsset( snapshot ) is null, "The live desktop again after Freeze this monitor", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( SettleMs, cancellation )
            .ConfigureAwait( false );

        var live = await PixelOn( overlay, overlay.TestOutput, LocalNames.LiveTestPng, RedPoint, cancellation )
            .ConfigureAwait( false );

        underneath.Kill( );
        await underneath
            .WaitForExitAsync( cancellation )
            .ConfigureAwait( false );

        return live;
    }

    /// <summary>The frozen desktop's asset, as JSON, or none while live.</summary>
    private static string? FrozenAsset( AppSnapshot snapshot ) => snapshot.State[PropertyNames.Viewport]![PropertyNames.Frozen]?[PropertyNames.Asset]
        ?.ToJsonString( );

    /// <summary>The asset of a monitor's frozen tile, as JSON, or none when that monitor has no tile.</summary>
    private static string? TileAsset( AppSnapshot snapshot, string output )
    {
        var tiles = snapshot.State[PropertyNames.Viewport]![PropertyNames.Frozen]?[LocalNames.Tiles] as JsonArray;
        var tile = tiles?.FirstOrDefault( entry => entry?[LocalNames.Output]?.GetValue<string>( ) == output );

        return tile?[PropertyNames.Asset]?.ToJsonString( );
    }

    /// <summary>Runs the palette's first result for a query, once two monitors have painted the keystrokes and the palette has filtered.</summary>
    private static async Task Choose( OwnedOverlay overlay, string query, CancellationToken cancellation )
    {
        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Type( query )
            .ConfigureAwait( false );

        await Task
            .Delay( SettleMs, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await Task
            .Delay( SettleMs, cancellation )
            .ConfigureAwait( false );
    }

    private static string? CurrentTool( AppSnapshot snapshot ) => snapshot.Session[PropertyNames.Tools]?[LocalNames.CurrentTool]?.GetValue<string>( );

    private static int Tiles( AppSnapshot snapshot ) =>
        snapshot.State[PropertyNames.Viewport]![PropertyNames.Frozen]?[LocalNames.Tiles] is JsonArray tiles ? tiles.Count : 0;

    private static async Task<SKColor> PixelOn( OwnedOverlay overlay, string output, string name, SKPointI point, CancellationToken cancellation )
    {
        using var shot = Png.Load( await overlay
            .Screenshot( name, cancellation, output: output )
            .ConfigureAwait( false ) );

        return shot.GetPixel( point.X, point.Y );
    }

    /// <summary>The least strong channel of a quadrant colour, under the image's darker checker squares too.</summary>
    private const int StrongChannel = 120;

    /// <summary>The most a quadrant colour has of a channel it lacks.</summary>
    private const int WeakChannel = 80;

    private static bool IsRed( SKColor color ) => color.Red > StrongChannel && color.Green < WeakChannel && color.Blue < WeakChannel;

    /// <summary>A blur of the red quadrant and its checker stays red, darker; a placeholder or the desktop's background would not.</summary>
    private static bool IsRedDominant( SKColor color ) => color.Red > 2 * Math.Max( color.Green, color.Blue ) && color.Red > WeakChannel;
}

file static class LocalNames
{
    internal const string AloneSecondPng = "alone-second.png";

    internal const string AloneTestPng = "alone-test.png";

    internal const string BackSecondPng = "back-second.png";

    internal const string Blur = "Blur";

    internal const string BlurredOverTile = "blurred_over_tile";

    internal const string BlurredSecondPng = "blurred-second.png";

    internal const string CurrentTool = "currentTool";

    internal const string ConfigJson = "freezing.json";

    internal const string Freezing = "freezing";

    internal const string FreezeFollowsTheToolbar = "freeze_follows_the_toolbar";

    internal const string FollowedSecondPng = "followed-second.png";

    internal const string FrozenSecondPng = "frozen-second.png";

    internal const string LiveSecondPng = "live-second.png";

    internal const string LiveTestPng = "live-test.png";

    internal const string LiveWithoutImage = "live_without_image";

    internal const string MonitorFreeze = "monitor-freeze";

    internal const string OneMonitorFrozen = "one_monitor_frozen";

    internal const string Output = "Output";

    internal const string Redaction = "Redaction";

    internal const string Tiles = "Tiles";

    internal const string TileShown = "tile_shown";

    internal const string UseSeveralMonitors = "useSeveralMonitors";
}
