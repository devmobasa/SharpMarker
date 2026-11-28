using SharpMarker.Interaction.Input;

namespace SharpMarker.TestSupport;

/// <summary>Observes the pointer contract across the changed touch transport, without changing the seat regression assertions.</summary>
internal sealed class TouchPointerSink
{
    private readonly OneFingerTouchAdapter _adapter = new( );

    private readonly Action<InputEvent> _receive;

    private readonly Action<TouchPointerEvents> _send;

    public TouchPointerSink( Action<InputEvent> receive )
    {
        _receive = receive;
        _send = Send;
    }

    public void Handle( InputEvent input )
    {
        if ( input is TouchFrame frame )
        {
            _adapter.Translate( frame, _send );
        }
        else if ( input is TouchCanceled canceled )
        {
            Send( _adapter.Cancel( canceled ) );
        }
        else if ( input is not PointerPressRejected )
        {
            _receive( input );
        }
    }

    private void Send( TouchPointerEvents events )
    {
        if ( events.First is { } first )
        {
            _receive( first );
        }

        if ( events.Second is { } second )
        {
            _receive( second );
        }
    }
}
