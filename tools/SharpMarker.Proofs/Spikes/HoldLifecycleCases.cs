using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Spikes;

internal sealed class HoldLifecycleCases(
    OwnedOverlay overlay,
    ShortcutPortal portal,
    HoldKeyboardDriver keyboard,
    HoldSteps steps,
    HoldKeyCases keys,
    CancellationToken cancellation )
{
    public async Task Lock( )
    {
        steps.Begin( );
        await keys
            .Press( )
            .ConfigureAwait( false );

        var socket = overlay.Private( EnvironmentNames.XDGRUNTIMEDIR, overlay.Environment[ToolingTokens.EnvironmentNames.WAYLANDDISPLAY] );
        var locker = overlay.Spawn( [overlay.Options.Dotnet, typeof( Program ).Assembly.Location, WidgetCommands.P0SessionLock, socket],
            ProtocolNames.SessionLock, input: true );

        await OwnedOverlay
            .Wait( ( ) => overlay
                .Trace( ProtocolNames.SessionLock )
                .Split( '\n' )
                .Contains( "locked" ), locker, "The actual Locked event before releasing any key", cancellation: cancellation )
            .ConfigureAwait( false );

        await steps
            .Observe( "Locked acknowledged, hold still active" )
            .ConfigureAwait( false );

        await keys
            .Release( )
            .ConfigureAwait( false );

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

        steps.Assert( "locker exited successfully", locker.ExitCode == 0 );
        await steps
            .Observe( "after unlock" )
            .ConfigureAwait( false );

        steps.Record( "release after actual Locked acknowledgement" );
        await keys
            .Plain( "plain H after unlocking" )
            .ConfigureAwait( false );
    }

    public async Task<HoldEventStream> Fence( HoldEventStream source, bool reload )
    {
        steps.Begin( );
        if ( keys.KeyName == TokenNames.H )
        {
            await steps
                .Key( WidgetCommands.DownSuper )
                .ConfigureAwait( false );

            await steps
                .Key( WidgetCommands.DownAlt )
                .ConfigureAwait( false );
        }

        await keyboard
            .Send( WidgetCommands.Down + keys.KeyName )
            .ConfigureAwait( false );

        // A real portal notification is deliberately retained outside the consumer until after recovery.
        // This probes a delayed owner-thread delivery, not a fabricated D-Bus event or an automatic production watcher.
        var delayed = await portal
            .Notification( cancellation )
            .ConfigureAwait( false );

        steps.Assert( "real activation captured for delayed delivery", delayed.Name == TokenNames.Activated && portal.IsCurrent( delayed ) );
        await steps
            .Observe( "hold remains active before source change" )
            .ConfigureAwait( false );

        if ( reload )
        {
            await overlay
                .Nested.Control( ["reload"], cancellation )
                .ConfigureAwait( false );

            await source
                .Expect( "configreloaded>>", cancellation )
                .ConfigureAwait( false );
        }
        else
        {
            await source
                .InjectEof( cancellation )
                .ConfigureAwait( false );
        }

        steps.Assert( "source acknowledged: " + source.LastEvent, true );
        var closing = portal.CloseSession( cancellation );
        steps.Assert( "old session fenced before awaiting close", !portal.IsCurrent( delayed ) );
        await closing.ConfigureAwait( false );
        await steps
            .Observe( "portal closed; queued notifications cannot revive hold" )
            .ConfigureAwait( false );

        // No fixed release timer: only now, after configreloaded or EOF and Session.Close, is the physical key released.
        await steps
            .Key( WidgetCommands.Up + keys.KeyName )
            .ConfigureAwait( false );

        await keys
            .ReleaseModifiers( )
            .ConfigureAwait( false );

        var recovered = new HoldEventStream( );
        try
        {
            await recovered
                .Connect( overlay, cancellation )
                .ConfigureAwait( false );

            steps.Assert( "fresh watcher acknowledged: " + recovered.LastEvent, true );
            await portal
                .OpenSession( cancellation )
                .ConfigureAwait( false );

            steps.Assert( "delayed activation rejected after fresh watcher and session", !portal.IsCurrent( delayed ) );
            await steps
                .Observe( "fresh session quiet" )
                .ConfigureAwait( false );

            await keys
                .Press( )
                .ConfigureAwait( false );

            await keys
                .Release( )
                .ConfigureAwait( false );

            steps.Record( reload ? "reload fences session and delayed activation" : "injected event-stream EOF fences session and delayed activation" );

            return recovered;
        }
        catch
        {
            recovered.Dispose( );

            throw;
        }
    }
}
