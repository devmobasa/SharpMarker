namespace SharpMarker.Proofs.Spikes;

internal sealed class HoldKeyCases( HoldSteps steps, bool dedicated )
{
    public string KeyName => dedicated ? "ScrollLock" : "H";

    public async Task Run( string? onlyCase )
    {
        if ( onlyCase is null )
        {
            await Plain( "plain H before holds" )
                .ConfigureAwait( false );

            if ( !dedicated )
            {
                await Negative( "H before modifiers", ["down H", "down Super", "down Alt", "up H", "up Alt", "up Super"] )
                    .ConfigureAwait( false );

                await Negative( "extra Shift at press", ["down Shift", "down Super", "down Alt", "down H", "up H", "up Alt", "up Super", "up Shift"] )
                    .ConfigureAwait( false );
            }
        }

        foreach ( var (name, changes, remaining) in new (string, string[], string[])[]
                 {
                     ("ordinary hold", [], []), ("Shift held at release", ["down Shift"], ["up Shift"]),
                     ("Shift released during hold", ["down Shift", "up Shift"], []), ("X released during hold", ["down X", "up X"], []),
                     ("SUPER released during hold", dedicated ? ["down Super", "up Super"] : ["up Super"], []),
                     ("ALT released during hold", dedicated ? ["down Alt", "up Alt"] : ["up Alt"], []),
                     ("both modifiers released during hold", dedicated ? ["down Super", "down Alt", "up Super", "up Alt"] : ["up Super", "up Alt"], [])
                 } )
        {
            if ( onlyCase is not null && name != onlyCase )
            {
                continue;
            }

            steps.Begin( );
            await Press( )
                .ConfigureAwait( false );

            foreach ( var command in changes )
            {
                await steps
                    .Key( command )
                    .ConfigureAwait( false );
            }

            await steps
                .Key( WidgetCommands.Up + KeyName, "Deactivated" )
                .ConfigureAwait( false );

            foreach ( var command in remaining )
            {
                await steps
                    .Key( command )
                    .ConfigureAwait( false );
            }

            await ReleaseModifiers( changes.Contains( "up Super" ), changes.Contains( "up Alt" ) )
                .ConfigureAwait( false );

            steps.Record( name );
        }

        if ( onlyCase is not null )
        {
            return;
        }

        steps.Begin( );
        await steps
            .Key( LocalNames.DownX )
            .ConfigureAwait( false );

        for ( var index = 0; index < 10; index++ )
        {
            await Press( )
                .ConfigureAwait( false );

            await Release( )
                .ConfigureAwait( false );
        }

        await steps
            .Key( LocalNames.UpX )
            .ConfigureAwait( false );

        steps.Record( "ten holds while X stays down" );
        await Plain( "plain H after repeated holds" )
            .ConfigureAwait( false );
    }

    public async Task Press( )
    {
        if ( !dedicated )
        {
            await steps
                .Key( WidgetCommands.DownSuper )
                .ConfigureAwait( false );

            await steps
                .Key( WidgetCommands.DownAlt )
                .ConfigureAwait( false );
        }

        await steps
            .Key( WidgetCommands.Down + KeyName, "Activated" )
            .ConfigureAwait( false );
    }

    public async Task Release( )
    {
        await steps
            .Key( WidgetCommands.Up + KeyName, "Deactivated" )
            .ConfigureAwait( false );

        await ReleaseModifiers( )
            .ConfigureAwait( false );
    }

    public async Task ReleaseModifiers( bool superReleased = false, bool altReleased = false )
    {
        if ( !dedicated && !altReleased )
        {
            await steps
                .Key( LocalNames.UpAlt )
                .ConfigureAwait( false );
        }

        if ( !dedicated && !superReleased )
        {
            await steps
                .Key( LocalNames.UpSuper )
                .ConfigureAwait( false );
        }
    }

    public Task Plain( string name ) => Negative( name, ["down H", "up H"] );

    private async Task Negative( string name, string[] commands )
    {
        steps.Begin( );
        foreach ( var command in commands )
        {
            await steps
                .Key( command )
                .ConfigureAwait( false );
        }

        await steps
            .Observe( "final quiet window" )
            .ConfigureAwait( false );

        steps.Record( name );
    }
}

file static class LocalNames
{
    internal const string DownX = "down X";

    internal const string UpAlt = "up Alt";

    internal const string UpSuper = "up Super";

    internal const string UpX = "up X";
}
