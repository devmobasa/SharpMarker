using SharpMarker.Interaction.Find;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    internal Outcome OpenFind( )
    {
        var finished = Text.FinishText( keep: true, exit: false );

        var existing = State.Surfaces.Items
            .OfType<FindTextSurface>( )
            .FirstOrDefault( );
        if ( existing is not null )
        {
            existing.FocusQuery( );

            return finished.Combine( Outcome.Consumed );
        }

        var context = new FindContext( State, this, Panels, Text, Scenes, ChangeView );
        context.Refresh( "", false );

        return finished.Combine( Chrome.OpenContextSurface( new FindTextSurface( context ) ) );
    }

    private void ObserveFindPointer( InputEvent input )
    {
        if ( input is not PointerButton press )
        {
            return;
        }

        foreach ( var surface in State.Surfaces.Items )
        {
            if ( surface is FindTextSurface find )
            {
                find.ObservePointer( press );
            }
        }
    }
}
