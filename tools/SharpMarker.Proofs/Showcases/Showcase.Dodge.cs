namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    private async Task Dodge( )
    {
        var rest = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        var toolbar = Demos.ControlsDodge.Toolbar( rest )!.Value;
        var x = ( int ) toolbar.MidX;
        await Move( x, ( int ) toolbar.Bottom + 10, 600 )
            .ConfigureAwait( false );

        await Pause( 1100 )
            .ConfigureAwait( false );

        var hovered = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Demos.ControlsDodge.Toolbar( hovered ) == toolbar, "Hover must leave the toolbar at rest." );
        Begin( "Hovering leaves the controls where you expect them" );
        await Pause( 900 )
            .ConfigureAwait( false );

        Caption( "" );
        await Move( x, 390, 350 )
            .ConfigureAwait( false );

        await overlay
            .Point( "down", cancellation )
            .ConfigureAwait( false );

        await Move( x, ( int ) toolbar.Bottom - 10, 1500 )
            .ConfigureAwait( false );

        await Pause( 650 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.ToolbarAsidePng )
            .ConfigureAwait( false );

        var aside = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Demos.ControlsDodge.Toolbar( aside )!.Value.Bottom < toolbar.Bottom - 40, "The toolbar must slide aside." );
        Caption( "Draw toward the toolbar  /  It slides aside" );
        await Pause( 900 )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Point( "up", cancellation )
            .ConfigureAwait( false );

        await Move( 900, 470, 450 )
            .ConfigureAwait( false );

        await Until( snapshot => Demos.ControlsDodge.Toolbar( snapshot ) == toolbar, "The toolbar returned" )
            .ConfigureAwait( false );

        Caption( "The ink stays visible  /  The toolbar comes back" );
        await Pause( 900 )
            .ConfigureAwait( false );

        Caption( "" );
        var status = rest
            .Nodes( PropertyNames.Status )
            .Single( );

        var (statusX, statusY) = OwnedOverlay.Center( status );
        await Move( statusX, 510, 300 )
            .ConfigureAwait( false );

        await overlay
            .Point( "down", cancellation )
            .ConfigureAwait( false );

        await Move( statusX, statusY, 1400 )
            .ConfigureAwait( false );

        await Pause( 700 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.StatusAsidePng )
            .ConfigureAwait( false );

        var moved = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( moved
                           .Nodes( PropertyNames.Status )
                           .Single( )[PropertyNames.Top]!.GetValue<float>( ) >
                       status[PropertyNames.Top]!.GetValue<float>( ) + 5, "The status line must slide aside." );

        Caption( "The status line makes room for ink too" );
        await Pause( 900 )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Point( "up", cancellation )
            .ConfigureAwait( false );

        await Move( 950, 560, 400 )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 2 &&
                                 snapshot
                                     .Nodes( PropertyNames.Status )
                                     .Single( )[PropertyNames.Top]!.GetValue<float>( ) ==
                                 status[PropertyNames.Top]!.GetValue<float>( ), "Both strokes are kept and controls returned" )
            .ConfigureAwait( false );

        Caption( "Release the stroke  /  Controls return to rest" );
        await Pause( 1400 )
            .ConfigureAwait( false );
    }
}

file static class LocalNames
{
    internal const string StatusAsidePng = "status-aside.png";

    internal const string ToolbarAsidePng = "toolbar-aside.png";
}
