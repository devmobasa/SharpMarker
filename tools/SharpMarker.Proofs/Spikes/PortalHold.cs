using System.Net.Sockets;
using System.Text.Json.Nodes;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Spikes;

/// <summary>The passthrough plan's hard gate. No application code uses this prototype.</summary>
internal sealed partial class PortalHold( OwnedOverlay overlay, ShortcutPortal portal, CancellationToken cancellation )
{
    public static readonly Proof Proof = new( ProofGroups.Spike, ProtocolNames.PortalHold, "P0: real GlobalShortcuts hold edges in private Hyprland", [],
        [CliOptions.Binding], [CliOptions.WithoutLocked, CliOptions.ReloadHeld], Run );

    private const string ScrollLockSessionLock = "scroll-lock-session-lock";

    private readonly JsonArray _cases = [];

    private static string ChordBinding( string binding ) => binding switch
    {
        TokenNames.Lua => """hl.bind("SUPER + ALT + H", hl.dsp.global("wayscriber:draw-hold"), {locked=true})""",
        ProtocolNames.IgnoreMods => """hl.bind("SUPER + ALT + H", hl.dsp.global("wayscriber:draw-hold"), {locked=true, ignore_mods=true})""",
        ProtocolNames.GuardedLua => """
                                    local press, release
                                    local action = hl.dsp.global("wayscriber:draw-hold")
                                    press = hl.bind("SUPER + ALT + H", function()
                                        hl.dispatch(action)
                                        press:set_enabled(false)
                                        release:set_enabled(true)
                                    end, {locked=true})
                                    release = hl.bind("H", function()
                                        hl.dispatch(action)
                                        release:set_enabled(false)
                                        press:set_enabled(true)
                                    end, {locked=true, release=true, ignore_mods=true})
                                    release:set_enabled(false)
                                    """,
        _ => throw new ArgumentException( "--binding must be lua, guarded-lua, ignore-mods or conf." )
    };

    private async Task Check( string name, string[] keys, int actions = 1 )
    {
        var edges = new JsonArray( );
        await overlay
            .Key( keys )
            .ConfigureAwait( false );

        try
        {
            for ( var index = 0; index < actions * 2; index++ )
            {
                edges.Add( await portal
                    .Edge( cancellation )
                    .ConfigureAwait( false ) );
            }
        }
        catch ( TimeoutException )
        {
            // Missing edges fail the gate below; keep all cases so one failure does not hide another.
        }

        await Task
            .Delay( 200, cancellation )
            .ConfigureAwait( false );

        while ( portal.TryEdge( out var extra ) )
        {
            edges.Add( extra );
        }

        Record( name, edges, OrderedPairs( edges, actions ) );
    }

    private static bool OrderedPairs( JsonArray edges, int actions )
    {
        if ( edges.Count != actions * 2 )
        {
            return false;
        }

        for ( var index = 0; index < edges.Count; index++ )
        {
            var expected = index % 2 == 0 ? "Activated" : "Deactivated";
            if ( edges[index]
                     ?.GetValue<string>( ) !=
                 expected )
            {
                return false;
            }
        }

        return true;
    }

    private void Record( string name, JsonArray edges, bool passed )
    {
        _cases.Add( new JsonObject
        {
            [ToolingTokens.PropertyNames.Name] = name,
            [PropertyNames.Edges] = edges,
            [ToolingTokens.PropertyNames.Passed] = passed
        } );

        overlay.Keep( ProtocolNames.EdgesJson, new JsonObject { [PropertyNames.Cases] = _cases.DeepClone( ) } );
        KeepCompositorLog( );
        Console.WriteLine( $"{name}: {edges.ToJsonString( )} ({(passed ? "PASS" : "FAIL")})" );
    }

    private async Task CheckReload( )
    {
        var eventPath = overlay.Private( EnvironmentNames.XDGRUNTIMEDIR,
            Path.Combine( PathNames.Hypr, overlay.Environment[EnvironmentNames.HYPRLANDINSTANCESIGNATURE], PathNames.Socket2Sock ) );

        using var socket = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        await socket
            .ConnectAsync( new UnixDomainSocketEndPoint( eventPath ), cancellation )
            .ConfigureAwait( false );

        using var stream = new NetworkStream( socket, ownsSocket: false );
        using var reader = new StreamReader( stream );
        var marker = "wayscriber-hold-ready," +
                     Guid
                         .NewGuid( )
                         .ToString( ConfigTokens.GuidFormats.Compact );

        await overlay
            .Nested.Control( ["dispatch", $"hl.dsp.event(\"{marker}\")"], cancellation )
            .ConfigureAwait( false );

        var ready = await EventLine( reader, "custom>>" + marker )
            .ConfigureAwait( false );

        var keyboard = overlay.Spawn( [
            WidgetCommands.Wtype, WidgetCommands.M, WidgetCommands.Logo, WidgetCommands.M, WidgetCommands.Alt, WidgetCommands.P, WidgetCommands.H,
            WidgetCommands.S, WidgetCommands.Value3000, WidgetCommands.WidgetCommandsP, WidgetCommands.H, WidgetCommands.WidgetCommandsM, WidgetCommands.Alt,
            WidgetCommands.WidgetCommandsM, WidgetCommands.Logo
        ], ProtocolNames.ReloadKeyboard );

        var edges = new JsonArray( await portal
            .Edge( cancellation )
            .ConfigureAwait( false ) );

        await overlay
            .Nested.Control( ["reload"], cancellation )
            .ConfigureAwait( false );

        var reloaded = await EventLine( reader, "configreloaded>>" )
            .ConfigureAwait( false );

        overlay.Keep( ProtocolNames.ReloadSourceJson, new JsonObject
        {
            [PropertyNames.Ready] = ready,
            [PropertyNames.Event] = reloaded,
            [ProtocolNames.ShortcutsAfterReload] = await overlay
                .Query( "globalshortcuts" )
                .ConfigureAwait( false )
        } );

        try
        {
            edges.Add( await portal
                .Edge( cancellation )
                .ConfigureAwait( false ) );
        }
        catch ( TimeoutException )
        {
            // A reload can destroy the helper's armed release binding without notifying the portal.
        }

        await keyboard
            .WaitForExitAsync( cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        while ( portal.TryEdge( out var extra ) )
        {
            edges.Add( extra );
        }

        Record( "configuration reloaded during a hold", edges, OrderedPairs( edges, 1 ) );
    }

    private async Task<string> EventLine( StreamReader reader, string expected )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( cancellation );
        deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        try
        {
            while ( await reader
                       .ReadLineAsync( deadline.Token )
                       .ConfigureAwait( false ) is { } line )
            {
                if ( line == expected )
                {
                    return line;
                }
            }
        }
        catch ( OperationCanceledException ) when ( !cancellation.IsCancellationRequested )
        {
            throw new ProofFailure( "The private compositor event socket did not report " + expected + " within five seconds." );
        }

        throw new ProofFailure( "The private compositor event socket closed before reporting " + expected );
    }

    private async Task CheckLock( string name, string[] keys, bool checkLockedTaps = false )
    {
        // Hyprland acknowledges a lock without surfaces after its five-second blank-frame deadline.
        var keyboard = overlay.Spawn( [WidgetCommands.Wtype, .. keys], ProtocolNames.LockKeyboard );

        var edges = new JsonArray( await portal
            .Edge( cancellation )
            .ConfigureAwait( false ) );

        var socket = overlay.Private( EnvironmentNames.XDGRUNTIMEDIR, overlay.Environment[ToolingTokens.EnvironmentNames.WAYLANDDISPLAY] );
        var lockTrace = checkLockedTaps ? ScrollLockSessionLock : ProtocolNames.SessionLock;
        var locker = overlay.Spawn( [overlay.Options.Dotnet, typeof( Program ).Assembly.Location, WidgetCommands.P0SessionLock, socket],
            lockTrace, input: true );

        try
        {
            await OwnedOverlay
                .Wait( ( ) => overlay
                    .Trace( lockTrace )
                    .Contains( "locked\n", StringComparison.Ordinal ), locker, "The ext-session-lock locked event", cancellation: cancellation )
                .ConfigureAwait( false );
        }
        finally
        {
            KeepCompositorLog( );
        }

        var beforeRelease = portal.TryEdge( out var early );
        if ( beforeRelease )
        {
            edges.Add( early );
        }
        else
        {
            try
            {
                edges.Add( await portal
                    .Edge( cancellation )
                    .ConfigureAwait( false ) );
            }
            catch ( TimeoutException )
            {
                // The required release failed while locked; preserve the evidence and unlock before failing the gate.
            }
        }

        await keyboard
            .WaitForExitAsync( cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 8 ), cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 200, cancellation )
            .ConfigureAwait( false );

        while ( portal.TryEdge( out var extra ) )
        {
            edges.Add( extra );
        }

        Record( name, edges, !beforeRelease && OrderedPairs( edges, 1 ) );

        if ( checkLockedTaps )
        {
            await TapScrollLockWithShift( ).ConfigureAwait( false );
        }

        await locker
            .StandardInput.WriteLineAsync( "unlock".AsMemory( ), cancellation )
            .ConfigureAwait( false );

        await locker
            .StandardInput.FlushAsync( cancellation )
            .ConfigureAwait( false );

        await locker
            .WaitForExitAsync( cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        Proof.Require( locker.ExitCode == 0, "The ext-session-lock fixture did not unlock cleanly." );
        if ( checkLockedTaps )
        {
            await RecordLockedTaps( ).ConfigureAwait( false );
        }
    }

    private async Task TapScrollLockWithShift( )
    {
        // wtype's modifier mask alone would let Hyprland forget its pending release between the taps.
        var keyboard = await HoldKeyboardDriver
            .Start( overlay, cancellation )
            .ConfigureAwait( false );

        string[] commands = [
            "down Shift",
            WidgetCommands.DownScrollLock,
            WidgetCommands.UpScrollLock,
            WidgetCommands.DownScrollLock,
            WidgetCommands.UpScrollLock,
            "up Shift"
        ];
        foreach ( var command in commands )
        {
            await keyboard
                .Send( command )
                .ConfigureAwait( false );
        }

        await keyboard
            .Finish( )
            .ConfigureAwait( false );
    }

    private async Task RecordLockedTaps( )
    {
        await Task
            .Delay( 200, cancellation )
            .ConfigureAwait( false );

        var edges = new JsonArray( );
        while ( portal.TryEdge( out var edge ) )
        {
            edges.Add( edge );
        }

        Record( "Scroll Lock tapped twice with Shift held before quick unlock", edges,
            edges.Count == 2 && edges.All( edge => edge?.GetValue<string>( ) == TokenNames.Deactivated ) );
    }

    private void KeepCompositorLog( )
    {
        var logs = overlay.Private( EnvironmentNames.XDGRUNTIMEDIR, "hypr" );
        foreach ( var log in Directory.EnumerateFiles( logs, ProtocolNames.HyprlandLog, SearchOption.AllDirectories ) )
        {
            File.Copy( log, Path.Combine( overlay.Output, PathNames.CompositorLog ), overwrite: true );
        }
    }
}
