namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    private async Task Boards( )
    {
        await Text( "01   The idea", 220, 340 )
            .ConfigureAwait( false );

        await Stroke( 220, 420, 520, 420, 400 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.N, "ctrl", "alt" )
            .ConfigureAwait( false );

        await Text( "02   The next step", 580, 420 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.B, "ctrl" )
            .ConfigureAwait( false );

        await Text( "03   A fresh perspective", 220, 340 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.W, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F )
            .ConfigureAwait( false );

        await Move( 1120, 650, 250 )
            .ConfigureAwait( false );

        await Pause( 400 )
            .ConfigureAwait( false );

        var keyboard = await Spikes
            .HoldKeyboardDriver.Start( overlay, cancellation )
            .ConfigureAwait( false );

        Begin( "" );
        try
        {
            await BoardPeekSteps
                .Run( keyboard.Send, async ( ) =>
                {
                    var strip = await Until( snapshot => snapshot
                                                             .Nodes( PropertyNames.PeekCard )
                                                             .Count( ) ==
                                                         4 &&
                                                         snapshot
                                                             .Nodes( PropertyNames.PeekStrip )
                                                             .Single( )[PropertyNames.Top]!.GetValue<float>( ) >=
                                                         7.9f, "All four live page previews" )
                        .ConfigureAwait( false );

                    Caption( "Boards at a glance  /  Hold F3" );
                    await Pause( 650 )
                        .ConfigureAwait( false );

                    await ClicklessCard( strip, 2 )
                        .ConfigureAwait( false );

                    await Until( snapshot => snapshot
                            .Nodes( PropertyNames.PeekFooter )
                            .Any( node => Label( node )
                                              .Contains( "Whiteboard", StringComparison.Ordinal ) &&
                                          Label( node )
                                              .Contains( "Page 2", StringComparison.Ordinal ) ), "The pointer choice reaching the application" )
                        .ConfigureAwait( false );

                    Caption( "Point at a page  /  Arrows choose too" );
                    await Pause( 450 )
                        .ConfigureAwait( false );
                }, async ( ) =>
                {
                    await Until( snapshot => snapshot
                            .Nodes( PropertyNames.PeekFooter )
                            .Any( node => Label( node )
                                .Contains( "Blackboard", StringComparison.Ordinal ) ), "Arrow chooses the blackboard" )
                        .ConfigureAwait( false );

                    await Pause( 500 )
                        .ConfigureAwait( false );

                    Caption( "" );
                }, cancellation )
                .ConfigureAwait( false );
        }
        finally
        {
            await keyboard
                .Finish( CancellationToken.None )
                .ConfigureAwait( false );
        }

        await Until( snapshot => !snapshot
                                     .Nodes( PropertyNames.PeekStrip )
                                     .Any( ) &&
                                 snapshot
                                     .ActiveScene[PropertyNames.Board]
                                     ?.GetValue<string>( ) ==
                                 TokenNames.Blackboard, "Release switches to the chosen blackboard" )
            .ConfigureAwait( false );

        Caption( "Release F3 to switch" );
        await Move( 1120, 650, 300 )
            .ConfigureAwait( false );

        await Pause( )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Press( PropertyNames.F3 )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                .Nodes( PropertyNames.BoardsPanel )
                .Any( ), "Tap opens the full panel" )
            .ConfigureAwait( false );

        Caption( "Tap F3 for the full boards and pages panel" );
        await Pause( 1500 )
            .ConfigureAwait( false );
    }

    private async Task ClicklessCard( AppSnapshot snapshot, int index )
    {
        var (x, y) = OwnedOverlay.Center( snapshot
            .Nodes( PropertyNames.PeekCard )
            .ElementAt( index ) );

        await Move( x, y, 650 )
            .ConfigureAwait( false );
    }

    internal async Task Text( string text, int x, int y )
    {
        await overlay
            .Press( PropertyNames.T )
            .ConfigureAwait( false );

        await Move( x, y, 180 )
            .ConfigureAwait( false );

        await overlay
            .Point( "down\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( text )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );
    }
}
