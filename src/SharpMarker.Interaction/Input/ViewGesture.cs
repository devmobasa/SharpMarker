using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Input;

/// <summary>Pointer pans settle on release; discrete zoom/pan input settles after 150 ms without motion.</summary>
internal sealed class ViewGesture( InteractionClock clock )
{
    private bool _held;

    internal long? Deadline { get; private set; }

    internal bool Active => _held || Deadline is not null;

    internal void BeginHeld( )
    {
        _held = true;
        Deadline = null;
    }

    internal void Changed( Viewport before, Viewport after )
    {
        if ( !_held && (before.Zoom != after.Zoom || before.Origin != after.Origin) )
        {
            Deadline = clock.After( TimeSpan.FromMilliseconds( 150 ) );
        }
    }

    internal void Tick( long now )
    {
        if ( Deadline <= now )
        {
            Deadline = null;
        }
    }

    internal void Settle( )
    {
        _held = false;
        Deadline = null;
    }
}
