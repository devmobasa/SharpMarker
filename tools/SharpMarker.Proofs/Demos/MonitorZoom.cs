using System.Text.Json.Nodes;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Zoom and freeze on a monitor away from the canvas anchor, and a toolbar kept on one monitor. TEST and SECOND side by side, with an image
/// of four coloured quadrants floating on SECOND only. The showing opens on TEST, which anchors the canvas there; the toolbar follows the
/// pointer to SECOND, whose surface sits 1000 to the right on the canvas. A stroke is drawn there, and a wheel zoom at its middle magnifies
/// SECOND around the pointer: the stroke stays under it, and the zoom's frozen desktop is SECOND's own, its quadrants where the zoom puts
/// them, never TEST's desktop or the black underlay a misplaced desktop would leave. Then the application starts again with the toolbar
/// pinned to SECOND: the showing opens there though the pointer is on TEST, and resting on TEST leaves it there; with SECOND passing input
/// through, a stroke on TEST still draws.
/// </summary>
internal static class MonitorZoom
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.MonitorZoom,
        "Zoom and freeze on a monitor away from the canvas anchor, and a toolbar pinned to one monitor.", [ProofOptions.AppOption], [], [], Run );

    private const int Width = 960;

    private const int Height = 540;

    private const int LayoutWidth = 1960;

    /// <summary>Where SECOND sits in the layout, and so on a canvas anchored at TEST.</summary>
    private const int SecondLeft = 1000;

    /// <summary>How long the pointer rests on a monitor, past the half second after which an unpinned toolbar follows it.</summary>
    private const int RestMs = 900;

    /// <summary>What the zoom's freeze and its first magnified frame take before the screenshot.</summary>
    private const int SettleMs = 600;

    /// <summary>The image's place on SECOND, in SECOND's own coordinates, as the window rule floats it.</summary>
    private static readonly SKRectI Pattern = SKRectI.Create( 100, 50, 400, 300 );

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

        // The overlay owns the image viewer, and ends it with the compositor.
        await overlay
            .ShowPattern( cancellation, Pattern.Width, Pattern.Height )
            .ConfigureAwait( false );

        var zoomed = await ZoomOnSecond( overlay, cancellation )
            .ConfigureAwait( false );

        var pinned = await PinnedToSecond( overlay, cancellation )
            .ConfigureAwait( false );

        return new JsonObject { [LocalNames.ZoomedInPlace] = zoomed, [LocalNames.PinnedToolbarStays] = pinned };
    }

    /// <summary>The showing opens on TEST, the toolbar follows to SECOND, and a zoom there magnifies SECOND's own frozen desktop.</summary>
    private static async Task<bool> ZoomOnSecond( OwnedOverlay overlay, CancellationToken cancellation )
    {
        await overlay
            .Gesture( $"move 300 450\nsleep {RestMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var app = await Launch( overlay, LocalNames.FollowingJson, LocalNames.Following, null, cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.TestOutput, "The showing opening on TEST",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( $"move 1700 480\nsleep {RestMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => IsOffTheAnchorOnSecond( snapshot, overlay.SecondOutput ), "The toolbar on SECOND, away from the anchor",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 1450 450\nsleep 150\ndown\nsleep 60\npath 1500,450 1600,450 1650,450\nsleep 150\nup", LayoutWidth, Height, cancellation,
                desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "The stroke on SECOND", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( $"move 1550 450\nsleep 150\nmods ctrl-alt\nscroll -3\nmods none\nsleep {SettleMs}", LayoutWidth, Height, cancellation,
                desktop: true )
            .ConfigureAwait( false );

        var zoomed = await app
            .SnapshotUntil( IsZoomedAndFrozen, "SECOND zoomed over its frozen desktop", cancellation: cancellation )
            .ConfigureAwait( false );

        var magnified = await Magnified( overlay, zoomed.State[PropertyNames.Viewport]!, cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );

        return magnified;
    }

    /// <summary>With the toolbar pinned to SECOND, the showing opens there though the pointer is on TEST, and resting on TEST leaves it.</summary>
    private static async Task<bool> PinnedToSecond( OwnedOverlay overlay, CancellationToken cancellation )
    {
        await overlay
            .Gesture( $"move 300 450\nsleep {RestMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var app = await Launch( overlay, LocalNames.PinnedJson, LocalNames.Pinned, overlay.SecondOutput, cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.SecondOutput, "The pinned showing opening on SECOND",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( $"move 320 460\nsleep {RestMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var stays = MonitorSteps.ActiveOutput( await app
            .Snapshot( LocalNames.Rested, cancellation )
            .ConfigureAwait( false ) ) == overlay.SecondOutput;

        Proof.Require( stays, "A pinned toolbar must stay on SECOND while the pointer rests on TEST." );

        var drawn = await DrawsBesidePassthrough( overlay, app, cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );

        return stays && drawn;
    }

    /// <summary>SECOND, which keeps the toolbar, passes input through, and a stroke on TEST draws there while SECOND keeps passing it through.</summary>
    private static async Task<bool> DrawsBesidePassthrough( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Press( PropertyNames.F6 )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( IsPassingThrough, "SECOND passing input through", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "move 300 300\nsleep 150\ndown\nsleep 60\npath 360,300 420,320 480,340\nsleep 150\nup", LayoutWidth, Height, cancellation,
                desktop: true )
            .ConfigureAwait( false );

        var drawn = await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "The stroke on TEST beside SECOND's passthrough", cancellation: cancellation )
            .ConfigureAwait( false );

        var kept = IsPassingThrough( drawn ) && MonitorSteps.ActiveOutput( drawn ) == overlay.SecondOutput;
        Proof.Require( kept, "SECOND must keep the toolbar and keep passing input through while TEST draws." );

        return kept;
    }

    private static bool IsPassingThrough( AppSnapshot snapshot ) => snapshot.State[PropertyNames.PassingThrough]?.GetValue<bool>( ) == true;

    private static async Task<OverlayApp> Launch( OwnedOverlay overlay, string file, string name, string? toolbar, CancellationToken cancellation )
    {
        var monitors = new JsonObject { [LocalNames.ToolbarRole] = toolbar };
        var config = overlay.Config( file,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject
                {
                    [PropertyNames.DefaultMode] = "transparent",
                    [LocalNames.UseSeveralMonitors] = true,
                    [LocalNames.Monitors] = monitors
                },
                [PropertyNames.Toolbar] = new JsonObject { [PropertyNames.IdleFade] = false },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( name, [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await MonitorSteps.FocusDrawing( overlay, app, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( ( ) => MonitorSteps.MappedOn( overlay, [overlay.TestOutput, overlay.SecondOutput] ), app.Process, "Both monitors",
                cancellation: cancellation )
            .ConfigureAwait( false );

        return app;
    }

    private static bool IsOffTheAnchorOnSecond( AppSnapshot snapshot, string secondOutput ) =>
        MonitorSteps.ActiveOutput( snapshot ) == secondOutput &&
        snapshot.State[PropertyNames.Viewport]![LocalNames.SurfaceOffset]![LocalNames.X]!.GetValue<double>( ) == SecondLeft;

    private static bool IsZoomedAndFrozen( AppSnapshot snapshot )
    {
        var viewport = snapshot.State[PropertyNames.Viewport]!;

        return viewport[PropertyNames.Zoom]!.GetValue<double>( ) > 1 && viewport[PropertyNames.Frozen] is JsonObject;
    }

    /// <summary>
    /// SECOND keeps the stroke under the pointer, and shows its own frozen desktop where the zoom puts it: a point of the image's red and
    /// yellow quadrants lands at its desktop place times the zoom plus the pan.
    /// </summary>
    private static async Task<bool> Magnified( OwnedOverlay overlay, JsonNode viewport, CancellationToken cancellation )
    {
        using var second = Png.Load( await overlay
            .Screenshot( LocalNames.ZoomedSecondPng, cancellation, output: overlay.SecondOutput )
            .ConfigureAwait( false ) );

        var zoom = viewport[PropertyNames.Zoom]!.GetValue<double>( );
        var pan = viewport[PropertyNames.Pan]!;
        var (panX, panY) = (pan[LocalNames.X]!.GetValue<double>( ), pan[LocalNames.Y]!.GetValue<double>( ));

        SKColor Shown( int x, int y ) => second.GetPixel( ( int ) Math.Round( x * zoom + panX ), ( int ) Math.Round( y * zoom + panY ) );

        // A point in each of two quadrants, away from the dark mark near the image's corner and from the chrome over the zoomed screen.
        var red = Shown( Pattern.Left + 60, Pattern.Top + 130 );
        var yellow = Shown( Pattern.Left + 300, Pattern.Top + 225 );
        var stroke = second.GetPixel( 550, 450 );
        var found = IsRed( stroke ) && IsRed( red ) && IsYellow( yellow );
        Proof.Require( found, $"SECOND must keep the stroke under the pointer ({stroke}) over its own frozen desktop ({red}, {yellow}) while zoomed." );

        return true;
    }

    /// <summary>The least strong channel of a quadrant colour, under the image's darker checker squares too.</summary>
    private const int StrongChannel = 120;

    /// <summary>The most a quadrant colour has of a channel it lacks.</summary>
    private const int WeakChannel = 80;

    private static bool IsRed( SKColor color ) => color.Red > StrongChannel && color.Green < WeakChannel && color.Blue < WeakChannel;

    private static bool IsYellow( SKColor color ) => color.Red > StrongChannel && color.Green > StrongChannel && color.Blue < WeakChannel;
}

file static class LocalNames
{
    internal const string Following = "following";

    internal const string FollowingJson = "following.json";

    internal const string MonitorZoom = "monitor-zoom";

    internal const string Monitors = "monitors";

    internal const string Pinned = "pinned";

    internal const string PinnedJson = "pinned.json";

    internal const string PinnedToolbarStays = "pinned_toolbar_stays";

    internal const string Rested = "rested";

    internal const string SurfaceOffset = "SurfaceOffset";

    internal const string ToolbarRole = "toolbar";

    internal const string UseSeveralMonitors = "useSeveralMonitors";

    internal const string X = "X";

    internal const string Y = "Y";

    internal const string ZoomedInPlace = "zoomed_in_place";

    internal const string ZoomedSecondPng = "zoomed-second.png";
}
