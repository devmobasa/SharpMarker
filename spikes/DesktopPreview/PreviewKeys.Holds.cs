using Avalonia.Input;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal enum PreviewKeyRoute
{
    Ignored,
    Consumed,
    Delivered,
    Text
}

internal sealed partial class PreviewKeys
{
    private PreviewKeyState _held = new PreviewKeyState.Empty( );

    internal bool HasActiveHolds( PreviewKeyReceiver? receiver = null ) => _held is PreviewKeyState.Holding held &&
        held.Presses.Values.Any( hold => hold is PreviewKeyHold.Active active && (receiver is null || active.Receiver == receiver) );

    internal PreviewKeyRoute RouteControls( PreviewSession session, KeyEventArgs args, bool pressed, bool canStart ) =>
        Route( session, args, pressed, canStart, PreviewKeyReceiver.Controls );

    internal PreviewKeyRoute RouteCanvas( PreviewSession session, KeyEventArgs args, bool pressed, bool canStart ) =>
        Route( session, args, pressed, canStart, PreviewKeyReceiver.Canvas );

    private PreviewKeyRoute Route( PreviewSession session, KeyEventArgs args, bool pressed, bool canStart, PreviewKeyReceiver receiver )
    {
        var key = PreviewKeyIdentity.Of( args );
        var now = session.Now;
        var produceText = false;
        var input = pressed && canStart ? ResolvePress( session, args, now, receiver, out produceText ) : null;

        PreviewKeyChange change = pressed ? new PreviewKeyChange.Pressed( key, now, input, receiver ) : new PreviewKeyChange.Released( key, now );
        var (delivery, handled) = Change( change );
        if ( delivery is null )
        {
            return handled ? PreviewKeyRoute.Consumed : PreviewKeyRoute.Ignored;
        }

        if ( delivery is not KeyEvent keyEvent )
        {
            session.Handle( delivery );

            return PreviewKeyRoute.Delivered;
        }

        var modifiers = pressed ? keyEvent.Mods : TranslateModifiers( args.KeyModifiers );
        Deliver( session, keyEvent, modifiers );

        return produceText && keyEvent.Pressed ? PreviewKeyRoute.Text : PreviewKeyRoute.Delivered;
    }

    private static KeyEvent? ResolvePress( PreviewSession session, KeyEventArgs args, long now, PreviewKeyReceiver receiver, out bool produceText )
    {
        produceText = false;
        var chord = ResolveChord( args );
        var input = new KeyEvent( now, chord.Key, "", true, false, chord.Modifiers ) { Symbol = args.KeySymbol };
        var command = CommandInput( session, input );
        if ( receiver == PreviewKeyReceiver.Controls )
        {
            return command;
        }

        produceText = session.Controller.Router.AcceptsText && ShouldProduceText( input );

        return command ?? input;
    }

    internal void CancelFocus( ) => Change( new PreviewKeyChange.FocusCanceled( ) );

    internal void DeactivateApplication( ) => Change( new PreviewKeyChange.ApplicationDeactivated( ) );

    private (InputEvent? Delivery, bool Handled) Change( PreviewKeyChange change )
    {
        var (next, delivery, handled) = PreviewKeyState.After( _held, change );
        _held = next;

        return (delivery, handled);
    }
}
