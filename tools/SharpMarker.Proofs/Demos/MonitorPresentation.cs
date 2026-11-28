using System.Text.Json.Nodes;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// The laser and the spotlight on a monitor away from the toolbar. TEST and SECOND side by side, with an image of four coloured quadrants
/// floating on SECOND, and the toolbar kept on TEST. With the laser, the pointer on SECOND shows the laser's white core there; with the
/// spotlight, SECOND dims away from the pointer while the opening around it stays as bright as before.
/// </summary>
internal static class MonitorPresentation
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.MonitorPresentation,
        "Show the laser and the spotlight on a monitor away from a toolbar kept on another.", [ProofOptions.AppOption], [], [], Run );

    private const int Width = 960;

    private const int Height = 540;

    private const int LayoutWidth = 1960;

    /// <summary>Where SECOND sits in the layout.</summary>
    private const int SecondLeft = 1000;

    /// <summary>How long the pointer rests, and a frame or two after a change shows.</summary>
    private const int SettleMs = 600;

    /// <summary>The image's place on SECOND, in SECOND's own coordinates, as the window rule floats it.</summary>
    private static readonly SKRectI Pattern = SKRectI.Create( 100, 50, 400, 300 );

    /// <summary>Where the pointer rests on SECOND: on the image's red quadrant, away from its dark corner mark.</summary>
    private static readonly SKPointI Pointer = new( Pattern.Left + 160, Pattern.Top + 110 );

    /// <summary>A point in the image's yellow quadrant, beyond the spotlight's opening around the pointer.</summary>
    private static readonly SKPointI Far = new( Pattern.Right - 20, Pattern.Bottom - 20 );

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

        await overlay
            .Gesture( $"move 300 450\nsleep {SettleMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        var app = await Launch( overlay, cancellation )
            .ConfigureAwait( false );

        var laser = await LaserOnSecond( overlay, app, cancellation )
            .ConfigureAwait( false );

        var spotlight = await SpotlightOnSecond( overlay, app, cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );

        return new JsonObject { [LocalNames.LaserShown] = laser, [LocalNames.SpotlightShown] = spotlight };
    }

    private static async Task<OverlayApp> Launch( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var config = overlay.Config( LocalNames.ConfigJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject
                {
                    [PropertyNames.DefaultMode] = "transparent",
                    [LocalNames.UseSeveralMonitors] = true,
                    [LocalNames.Monitors] = new JsonObject { [LocalNames.ToolbarRole] = overlay.TestOutput }
                },
                [PropertyNames.Toolbar] = new JsonObject { [PropertyNames.IdleFade] = false },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( LocalNames.Presenting, [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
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

    /// <summary>With the laser, the pointer resting on SECOND shows the laser's white core there, while the toolbar stays on TEST.</summary>
    private static async Task<bool> LaserOnSecond( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        // L turns the laser pointer on, on the keyboard of TEST, which keeps the toolbar.
        await overlay
            .Press( LocalNames.LaserKey )
            .ConfigureAwait( false );

        await RestOnSecond( overlay, cancellation )
            .ConfigureAwait( false );

        var core = await PixelsOnSecond( overlay, LocalNames.LaserSecondPng, cancellation, Pointer )
            .ConfigureAwait( false );

        var shown = IsWhite( core[0] ) && await IsToolbarOnTest( app, overlay, cancellation )
            .ConfigureAwait( false );

        Proof.Require( shown, $"The laser's core must show on SECOND under the pointer, found {core[0]}, with the toolbar kept on TEST." );

        return shown;
    }

    /// <summary>With the spotlight, SECOND dims away from the pointer, and its opening around the pointer stays as bright as before.</summary>
    private static async Task<bool> SpotlightOnSecond( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        var lit = await PixelsOnSecond( overlay, LocalNames.BeforeSpotlightPng, cancellation, Far, Beside )
            .ConfigureAwait( false );

        // Shift+F turns the spotlight on instead.
        await overlay
            .Chord( PropertyNames.F, "shift" )
            .ConfigureAwait( false );

        await RestOnSecond( overlay, cancellation )
            .ConfigureAwait( false );

        var spotlit = await PixelsOnSecond( overlay, LocalNames.SpotlightSecondPng, cancellation, Far, Beside )
            .ConfigureAwait( false );

        var shown = IsDimmed( spotlit[0], lit[0] ) && !IsDimmed( spotlit[1], lit[1] ) && await IsToolbarOnTest( app, overlay, cancellation )
            .ConfigureAwait( false );

        Proof.Require( shown, $"The spotlight must dim SECOND away from the pointer ({lit[0]} to {spotlit[0]}) and not beside it ({lit[1]} to {spotlit[1]})." );

        return shown;
    }

    /// <summary>Beside the pointer, clear of the laser's dot, where the spotlight's opening leaves the image as it was.</summary>
    private static readonly SKPointI Beside = new( Pointer.X + 40, Pointer.Y );

    /// <summary>The pointer moves onto SECOND and rests, moving a little so the controller sees it there.</summary>
    private static Task RestOnSecond( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var (x, y) = (SecondLeft + Pointer.X, Pointer.Y);

        return overlay.Gesture( $"move {x - 20} {y}\nsleep 100\nmove {x} {y}\nsleep {SettleMs}", LayoutWidth, Height, cancellation, desktop: true );
    }

    private static async Task<bool> IsToolbarOnTest( OverlayApp app, OwnedOverlay overlay, CancellationToken cancellation )
    {
        var snapshot = await app.Snapshot( cancellation: cancellation ).ConfigureAwait( false );

        return MonitorSteps.ActiveOutput( snapshot ) == overlay.TestOutput;
    }

    private static async Task<SKColor[]> PixelsOnSecond( OwnedOverlay overlay, string name, CancellationToken cancellation, params SKPointI[] points )
    {
        using var second = Png.Load( await overlay
            .Screenshot( name, cancellation, output: overlay.SecondOutput )
            .ConfigureAwait( false ) );

        return [.. points.Select( point => second.GetPixel( point.X, point.Y ) )];
    }

    /// <summary>The least each channel of the laser's white core has, over the image's red quadrant.</summary>
    private const int WhiteChannel = 200;

    /// <summary>A spotlight's dim leaves at most this share of what a pixel had; the opening leaves more.</summary>
    private const float DimmedShare = 0.8f;

    private static bool IsWhite( SKColor color ) => color.Red > WhiteChannel && color.Green > WhiteChannel && color.Blue > WhiteChannel;

    private static bool IsDimmed( SKColor now, SKColor lit ) => Brightness( now ) < DimmedShare * Brightness( lit );

    private static int Brightness( SKColor color ) => color.Red + color.Green + color.Blue;
}

file static class LocalNames
{
    internal const string BeforeSpotlightPng = "before-spotlight.png";

    internal const string ConfigJson = "presenting.json";

    internal const string LaserKey = "l";

    internal const string LaserSecondPng = "laser-second.png";

    internal const string LaserShown = "laser_shown";

    internal const string MonitorPresentation = "monitor-presentation";

    internal const string Monitors = "monitors";

    internal const string Presenting = "presenting";

    internal const string SpotlightSecondPng = "spotlight-second.png";

    internal const string SpotlightShown = "spotlight_shown";

    internal const string ToolbarRole = "toolbar";

    internal const string UseSeveralMonitors = "useSeveralMonitors";
}
