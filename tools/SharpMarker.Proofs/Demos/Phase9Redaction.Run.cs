using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static partial class Phase9Redaction
{
    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var toggle = await ToggleFreeze( overlay, cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.RedactionJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Toolbar] = new JsonObject { [ToolingTokens.PropertyNames.Layout] = "Advanced" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 60 }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.RedactionWayscriber )
        ];

        var app = await overlay
            .Launch( "redaction", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await WithoutFreeze( overlay, app, cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var startup = await overlay
            .Launch( ProtocolNames.StartupTransparent, [.. arguments, CliOptions.Mode, "transparent"], cancellation: cancellation )
            .ConfigureAwait( false );

        await LiveStartAndFreeze( overlay, startup, cancellation )
            .ConfigureAwait( false );

        var original = await ModesOverImage( overlay, startup, cancellation )
            .ConfigureAwait( false );

        await SanitizedCopy( overlay, startup, original, cancellation )
            .ConfigureAwait( false );

        await startup
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var restored = await overlay
            .Launch( ProtocolNames.RedactionRestored, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var again = await restored
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Phase9Scene.Same( Phase9Scene.Records( again ), Phase9Scene.Records( original ) ), "A restart must restore the same redactions" );
        await overlay
            .Screenshot( ProtocolNames.RestoredPng )
            .ConfigureAwait( false );

        await restored
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [ProtocolNames.FreezeToggle] = toggle,
            [ProtocolNames.SecureWithoutFreeze] = true,
            [ProtocolNames.StartupModeLive] = true,
            [ProtocolNames.FreezeInMemoryOnly] = true,
            [ProtocolNames.UndoReturnsLive] = true,
            [ProtocolNames.GoLiveKeepsBlurs] = true,
            [ProtocolNames.FourModesOverImage] = true,
            [ProtocolNames.SanitizedCopy] = true,
            [ProtocolNames.OriginalRetained] = true,
            [PropertyNames.Restart] = true
        };
    }

    /// <summary>
    /// The explicit shortcut captures once. A later Pixelate and its undo keep those pixels without capturing, Escape goes live,
    /// and hiding and showing the daemon again starts live without capturing. The application counts its own direct captures.
    /// </summary>
    private static async Task<JsonObject> ToggleFreeze( OwnedOverlay overlay, CancellationToken cancellation )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "The owned compositor runs on Linux." );
        }

        var config = overlay.Config( ProtocolNames.FreezeToggleJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [PropertyNames.Capture] = new JsonObject { [ToolingTokens.PropertyNames.AllowPortalFallback] = false }
            } );

        var app = await overlay
            .Launch( ProtocolNames.ProtocolNamesFreezeToggle, [
                CliOptions.Daemon, CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config,
                CliOptions.Session, overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.FreezeToggleWayscriber )
            ], cancellation: cancellation )
            .ConfigureAwait( false );

        // The application counts the desktop captures it starts; no tool is wrapped to count them.
        static int Captures( AppSnapshot snapshot ) => snapshot.State[PropertyNames.DesktopCaptures]!.GetValue<int>( );

        var opened = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !Frozen( opened ) && Captures( opened ) == 0, "Opening must start live without capturing" );
        await overlay
            .Chord( PropertyNames.F, "ctrl", "shift" )
            .ConfigureAwait( false );

        var frozen = await app
            .SnapshotUntil( snapshot => snapshot
                                            .State[PropertyNames.Viewport]?[PropertyNames.Frozen]?[PropertyNames.Verified]
                                            ?.GetValue<bool>( ) ==
                                        true, "Ctrl+Shift+F must freeze verified desktop pixels", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( frozen.State[PropertyNames.Viewport]![PropertyNames.Zoom]!.GetValue<double>( ) == 1 &&
                       frozen
                           .Nodes( PropertyNames.ZoomPillLive )
                           .Any( ), "The freeze at 100% must offer Go live" );

        Proof.Require( Captures( frozen ) == 1, "The toggle must capture exactly once" );
        var asset = frozen.State[PropertyNames.Viewport]![PropertyNames.Frozen]![PropertyNames.Asset]!.ToJsonString( );
        await overlay
            .Screenshot( ProtocolNames.ToggleFrozenPng )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Redaction" )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Pixelate" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 240 280\ndown\nwarp 420 400\nup", cancellation )
            .ConfigureAwait( false );

        var pixelated = await app
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        1, "Pixelate must draw on the held freeze", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require(
            Mode( pixelated, 0 ) == TokenNames.Pixelate &&
            Frozen( pixelated ) &&
            pixelated.State[PropertyNames.Viewport]![PropertyNames.Frozen]![PropertyNames.Asset]!.ToJsonString( ) == asset &&
            Captures( pixelated ) == 1, "Pixelate must reuse the frozen pixels without a new capture" );

        await overlay
            .Screenshot( ProtocolNames.TogglePixelatePng )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Select tool" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.A, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Equal, "ctrl", "alt" )
            .ConfigureAwait( false );

        var selected = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( selected.State[PropertyNames.Selection]!.AsArray( )
                           .Count ==
                       1 &&
                       selected.State[PropertyNames.Viewport]![PropertyNames.Zoom]!.GetValue<double>( ) > 1,
            "The Escape check must start zoomed with a selected Pixelate" );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var unzoomed = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Frozen( unzoomed ) &&
                       unzoomed.State[PropertyNames.Viewport]![PropertyNames.Zoom]!.GetValue<double>( ) == 1 &&
                       unzoomed.State[PropertyNames.Selection]!.AsArray( )
                           .Count ==
                       1 &&
                       Captures( unzoomed ) == 1, "Escape must reset zoom before selection or the held freeze" );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var deselected = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Frozen( deselected ) &&
                       deselected.State[PropertyNames.Selection]!.AsArray( )
                           .Count ==
                       0 &&
                       Captures( deselected ) == 1, "Escape must clear selection before the held freeze" );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        var undone = await app
            .SnapshotUntil( snapshot => Phase9Scene.Records( snapshot )
                                            .Count ==
                                        0, "Undo must remove the Pixelate", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Frozen( undone ) && Captures( undone ) == 1, "Undo must keep the explicit freeze without capturing" );
        await overlay
            .Screenshot( ProtocolNames.ToggleUndonePng )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var live = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !Frozen( live ) && Captures( live ) == 1, "Escape must go live without capturing" );

        await overlay
            .Chord( PropertyNames.F, "ctrl", "shift" )
            .ConfigureAwait( false );

        var refrozen = await app
            .SnapshotUntil( Frozen, "The next toggle must freeze again", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Captures( refrozen ) == 2, "Each freeze toggle must capture once" );
        await overlay
            .Chord( PropertyNames.Equal, "ctrl", "alt" )
            .ConfigureAwait( false );

        var zoomed = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( zoomed.State[PropertyNames.Viewport]![PropertyNames.Zoom]!.GetValue<double>( ) > 1 && Captures( zoomed ) == 2,
            "Zoom must magnify the held pixels without capturing" );

        app.Signal( HarnessSignal.Activate );
        await OwnedOverlay
            .WaitAsync( async ( ) => !await overlay
                .Mapped( )
                .ConfigureAwait( false ), app.Process, "The hidden frozen overlay", cancellation: cancellation )
            .ConfigureAwait( false );

        // SIGUSR1 toggles are debounced; this is a later showing, not a repeated activation.
        await Task
            .Delay( 500, cancellation )
            .ConfigureAwait( false );

        app.Signal( HarnessSignal.Activate );
        await OwnedOverlay
            .WaitAsync( overlay.Mapped, app.Process, "The shown overlay", cancellation: cancellation )
            .ConfigureAwait( false );

        var reshown = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !Frozen( reshown ) && reshown.State[PropertyNames.Viewport]![PropertyNames.Zoom]!.GetValue<double>( ) == 1 && Captures( reshown ) == 2,
            "Showing again must start live at 100% without capturing" );

        Proof.Require( !(reshown
                             .State[PropertyNames.Notice]
                             ?.GetValue<string>( ) ??
                         "").StartsWith( "Screen frozen", StringComparison.Ordinal ), "Showing live must not retain the freeze notice" );

        await overlay
            .Screenshot( ProtocolNames.ToggleReshownPng )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [ProtocolNames.VerifiedAt100Percent] = true,
            [ProtocolNames.PixelateReusesPixels] = true,
            [ProtocolNames.UndoKeepsFreeze] = true,
            [ProtocolNames.EscapeGoesLive] = true,
            [ProtocolNames.EscapeResetsZoomBeforeLive] = true,
            [ProtocolNames.EscapeClearsSelectionBeforeLive] = true,
            [ProtocolNames.ReshowStartsLiveWithoutCapture] = true,
            [ProtocolNames.ZoomedReshowAt100Percent] = true,
            [ProtocolNames.ReshowClearsFreezeNotice] = true,
            [ProtocolNames.CaptureCalls] = 2
        };
    }

    /// <summary>Secure redaction needs no freeze over a transparent overlay, and a blur on the whiteboard needs none either.</summary>
    private static async Task WithoutFreeze( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Palette( "Redaction" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 240 280\ndown\nwarp 420 400\nup", cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 1000, cancellation )
            .ConfigureAwait( false );

        var secure = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Board( secure ) == ConfigTokens.TokenNames.Overlay && !Frozen( secure ),
            "A secure redaction must not freeze the desktop: " + secure.ActiveScene.ToJsonString( ) );

        Proof.Require( Phase9Scene.Records( secure )
                           .Count ==
                       1, "One secure redaction must be drawn" );

        Proof.Require( Mode( secure, 0 ) == TokenNames.Secure, "The default redaction must be Secure, found " + Mode( secure, 0 ) );
        await overlay
            .Screenshot( ProtocolNames.SecureNoFreezePng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Whiteboard" )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Blur" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 240 280\ndown\nwarp 420 400\nup", cancellation )
            .ConfigureAwait( false );

        var board = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Board( board ) == TokenNames.Whiteboard && !Frozen( board ), "A blur on the whiteboard must need no freeze, found " + Board( board ) );
    }
}
