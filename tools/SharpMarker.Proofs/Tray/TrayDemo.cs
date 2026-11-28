using System.Text.Json.Nodes;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Tray;

internal static class TrayDemo
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "tray", "StatusNotifierItem menu and watcher restarts on an owned bus and compositor.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 960, 640, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.TrayJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] =
                    new JsonObject { [ToolingTokens.PropertyNames.PreferredOutput] = "TEST", [PropertyNames.OnboardingHints] = false },
                [LocalNames.Daemon] = new JsonObject { [LocalNames.ActivationDebounceMs] = 0 },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [PropertyNames.RestoreOnStart] = false }
            } );

        // Start without a watcher; the daemon must retain its hidden session and register when a host appears.
        var app = await overlay
            .Launch( LocalNames.TrayDaemon, [CliOptions.Daemon, CliOptions.Config, config], mapped: false, cancellation: cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => app.Log.Contains( "waiting for StatusNotifierWatcher", StringComparison.Ordinal ), app.Process, "No tray host notice",
                cancellation: cancellation )
            .ConfigureAwait( false );

        using var first = new TrayHost( overlay.Environment[EnvironmentNames.DBUSSESSIONBUSADDRESS] );
        await first
            .Start( )
            .ConfigureAwait( false );

        var item = await first
            .Registered( )
            .ConfigureAwait( false );

        await State( first, "Hidden", cancellation )
            .ConfigureAwait( false );

        await Icon( first, overlay, "hidden" )
            .ConfigureAwait( false );

        await first
            .Activate( )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( overlay.Mapped, app.Process, "Tray activation shows overlay", cancellation: cancellation )
            .ConfigureAwait( false );

        await State( first, "Shown", cancellation )
            .ConfigureAwait( false );

        await Icon( first, overlay, "shown" )
            .ConfigureAwait( false );

        await first
            .Click( 2 )
            .ConfigureAwait( false );

        await State( first, "Passthrough", cancellation )
            .ConfigureAwait( false );

        await Icon( first, overlay, "passthrough" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.PassthroughPng )
            .ConfigureAwait( false );

        await first
            .Click( 2 )
            .ConfigureAwait( false );

        await State( first, "Shown", cancellation )
            .ConfigureAwait( false );

        await first
            .Click( 3 )
            .ConfigureAwait( false );

        await State( first, "Frozen", cancellation )
            .ConfigureAwait( false );

        await Icon( first, overlay, "frozen" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.FrozenPng )
            .ConfigureAwait( false );

        await first
            .Click( 3 )
            .ConfigureAwait( false );

        await State( first, "Shown", cancellation )
            .ConfigureAwait( false );

        var boards = (await first
                .Layout( )
                .ConfigureAwait( false ))
            .Root.All.Where( node => node.Id >= 100 )
            .ToArray( );

        var whiteboard = boards.Single( board => board.Label == LocalNames.Whiteboard );
        await first
            .Click( whiteboard.Id )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => (await first
                    .Properties( )
                    .ConfigureAwait( false ))[LocalNames.ToolTip]
                .GetItem( 3 )
                .GetString( )
                .Contains( "Whiteboard", StringComparison.Ordinal ), app.Process, "Tray board switch", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 300 300\ndown\nwarp 500 400\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.BoardPng )
            .ConfigureAwait( false );

        await first
            .Click( 1 )
            .ConfigureAwait( false );

        await State( first, "Hidden", cancellation )
            .ConfigureAwait( false );

        Proof.Require( !await overlay
            .Mapped( )
            .ConfigureAwait( false ), "Hide must unmap the overlay." );

        first.Dispose( );
        using var restarted = new TrayHost( overlay.Environment[EnvironmentNames.DBUSSESSIONBUSADDRESS] );
        await restarted
            .Start( )
            .ConfigureAwait( false );

        Proof.Require( await restarted
                           .Registered( )
                           .ConfigureAwait( false ) ==
                       item, "Watcher restart must retain the same daemon item." );

        await State( restarted, "Hidden", cancellation )
            .ConfigureAwait( false );

        await restarted
            .Restart( )
            .ConfigureAwait( false );

        Proof.Require( await restarted
                           .Registered( )
                           .ConfigureAwait( false ) ==
                       item, "Reacquiring the watcher name on the same connection must register again." );

        await restarted
            .Click( 7 )
            .ConfigureAwait( false );

        Proof.Require( await app
                           .Exit( 35 )
                           .ConfigureAwait( false ) ==
                       0, "Tray quit must save and stop cleanly." );

        var session = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.WayscriberDefaultWayscriber );
        Proof.Require( File.Exists( session ), "Tray quit must retain the session saved on hide." );
        var saved = JsonNode.Parse( await File
            .ReadAllTextAsync( session, cancellation )
            .ConfigureAwait( false ) )!;

        Proof.Require( saved[ToolingTokens.PropertyNames.Document]![ToolingTokens.PropertyNames.Scenes]!
            .AsArray( )
            .Any( page => page![ToolingTokens.PropertyNames.Shapes]!.AsArray( )
                              .Count >
                          0 ), "Tray hide and quit must retain the drawn ink." );

        return new JsonObject
        {
            [LocalNames.LateWatcher] = true,
            [LocalNames.WatcherRestart] = true,
            [LocalNames.WatcherNameRestart] = true,
            [LocalNames.States] = new JsonArray( "Hidden", "Shown", "Passthrough", "Frozen" ),
            [LocalNames.BoardSwitch] = true,
            [LocalNames.QuitExitCode] = 0,
            [LocalNames.SessionSaved] = true,
            [LocalNames.DesktopSessionUsed] = false
        };
    }

    private static Task State( TrayHost host, string state, CancellationToken cancellation ) => OwnedOverlay.WaitAsync( async ( ) => (await host
            .Properties( )
            .ConfigureAwait( false ))[LocalNames.ToolTip]
        .GetItem( 3 )
        .GetString( )
        .StartsWith( state + " ·", StringComparison.Ordinal ), null, "Tray state " + state, cancellation: cancellation );

    private static async Task Icon( TrayHost host, OwnedOverlay overlay, string state )
    {
        var icon = (await host
                .Properties( )
                .ConfigureAwait( false ))[LocalNames.IconPixmap]
            .GetItem( 1 );

        var size = icon
            .GetItem( 0 )
            .GetInt32( );

        var bytes = icon
            .GetItem( 2 )
            .GetArray<byte>( );

        using var bitmap = new SKBitmap( size, size );
        for ( var y = 0; y < size; y++ )
        {
            for ( var x = 0; x < size; x++ )
            {
                var offset = (y * size + x) * 4;
                bitmap.SetPixel( x, y, new( bytes[offset + 1], bytes[offset + 2], bytes[offset + 3], bytes[offset] ) );
            }
        }

        using var image = SKImage.FromBitmap( bitmap );
        using var data = image.Encode( SKEncodedImageFormat.Png, 100 );
        using var output = File.Create( Path.Combine( overlay.Output, LocalNames.Icon + state + ToolingTokens.PathNames.Png ) );
        data.SaveTo( output );
    }
}

file static class LocalNames
{
    internal const string ActivationDebounceMs = "activationDebounceMs";

    internal const string BoardSwitch = "board_switch";

    internal const string Daemon = "daemon";

    internal const string DesktopSessionUsed = "desktop_session_used";

    internal const string Icon = "icon-";

    internal const string IconPixmap = "IconPixmap";

    internal const string LateWatcher = "late_watcher";

    internal const string QuitExitCode = "quit_exit_code";

    internal const string SessionSaved = "session_saved";

    internal const string WayscriberDefaultWayscriber = "wayscriber/default.wayscriber";

    internal const string States = "states";

    internal const string ToolTip = "ToolTip";

    internal const string TrayDaemon = "tray-daemon";

    internal const string TrayJson = "tray.json";

    internal const string WatcherNameRestart = "watcher_name_restart";

    internal const string WatcherRestart = "watcher_restart";

    internal const string Whiteboard = "Whiteboard";
}
