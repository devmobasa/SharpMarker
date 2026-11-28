using System.Collections.Immutable;
using Avalonia.Input;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal enum PreviewKeyReceiver
{
    Canvas,
    Controls
}

internal readonly record struct PreviewKeyIdentity( PhysicalKey Position, Key LogicalKey )
{
    internal static PreviewKeyIdentity Of( KeyEventArgs args ) =>
        args.PhysicalKey == PhysicalKey.None ? new( PhysicalKey.None, args.Key ) : new( args.PhysicalKey, Key.None );
}

internal abstract record PreviewKeyState
{
    private PreviewKeyState( )
    {
    }

    internal sealed record Empty : PreviewKeyState;

    internal sealed record Holding( ImmutableDictionary<PreviewKeyIdentity, PreviewKeyHold> Presses ) : PreviewKeyState;

    internal static (PreviewKeyState Next, InputEvent? Delivery, bool Handled) After( PreviewKeyState state, PreviewKeyChange change ) =>
        (state, change) switch
        {
            (Empty, PreviewKeyChange.Pressed { Input: { } input } pressed ) =>
                Start( ImmutableDictionary<PreviewKeyIdentity, PreviewKeyHold>.Empty, pressed, input ),
            (Holding held, PreviewKeyChange.Pressed pressed ) => Press( held, pressed ),
            (Holding held, PreviewKeyChange.Released released ) when held.Presses.TryGetValue( released.Key, out var hold ) =>
                (WithPresses( held.Presses.Remove( released.Key ) ), Release( hold, released.Timestamp ), true),
            (Holding held, PreviewKeyChange.FocusCanceled ) => (KeepSuppressed( held ), null, false),
            (Holding, PreviewKeyChange.ApplicationDeactivated ) => (new Empty( ), null, false),
            _ => (state, null, false)
        };

    private static (PreviewKeyState Next, InputEvent? Delivery, bool Handled) Press( Holding held, PreviewKeyChange.Pressed pressed ) =>
        held.Presses.GetValueOrDefault( pressed.Key ) switch
        {
            PreviewKeyHold.Active active => Repeat( held, pressed, active ),
            PreviewKeyHold.Suppressed => (held, null, true),
            _ when pressed.Input is { } input => Start( held.Presses, pressed, input ),
            _ => (held, null, false)
        };

    private static (PreviewKeyState Next, InputEvent? Delivery, bool Handled) Start( ImmutableDictionary<PreviewKeyIdentity, PreviewKeyHold> presses,
        PreviewKeyChange.Pressed pressed, KeyEvent input )
    {
        var active = new PreviewKeyHold.Active( input, pressed.Receiver );

        return (new Holding( presses.Add( pressed.Key, active ) ), input, true);
    }

    private static (PreviewKeyState Next, InputEvent? Delivery, bool Handled) Repeat( Holding held, PreviewKeyChange.Pressed pressed,
        PreviewKeyHold.Active active )
    {
        var original = active.Input;
        if ( CanRepeat( pressed, active ) )
        {
            return (held, original with { Timestamp = pressed.Timestamp, Repeat = true }, true);
        }

        var suppressed = new Holding( held.Presses.SetItem( pressed.Key, new PreviewKeyHold.Suppressed( ) ) );

        return (suppressed, new KeyHoldCanceled( pressed.Timestamp, original.Key ), true);
    }

    private static bool CanRepeat( PreviewKeyChange.Pressed pressed, PreviewKeyHold.Active active ) =>
        pressed.Receiver == active.Receiver && pressed.Input is { } current && current.Key == active.Input.Key && current.Mods == active.Input.Mods;

    private static KeyEvent? Release( PreviewKeyHold hold, long timestamp ) =>
        hold is PreviewKeyHold.Active active ? End( active.Input, timestamp ) : null;

    private static KeyEvent End( KeyEvent input, long timestamp ) => input with { Timestamp = timestamp, Pressed = false, Repeat = false };

    private static PreviewKeyState KeepSuppressed( Holding held )
    {
        var active = held.Presses
            .Where( entry => entry.Value is PreviewKeyHold.Active )
            .Select( entry => entry.Key );

        return WithPresses( held.Presses.RemoveRange( active ) );
    }

    private static PreviewKeyState WithPresses( ImmutableDictionary<PreviewKeyIdentity, PreviewKeyHold> presses ) =>
        presses.IsEmpty ? new Empty( ) : new Holding( presses );
}

internal abstract record PreviewKeyHold
{
    private PreviewKeyHold( )
    {
    }

    internal sealed record Active( KeyEvent Input, PreviewKeyReceiver Receiver ) : PreviewKeyHold;

    internal sealed record Suppressed : PreviewKeyHold;
}

internal abstract record PreviewKeyChange
{
    private PreviewKeyChange( )
    {
    }

    // A missing input means this keydown would be refused or left to the window's native input path.
    internal sealed record Pressed( PreviewKeyIdentity Key, long Timestamp, KeyEvent? Input, PreviewKeyReceiver Receiver ) : PreviewKeyChange;

    internal sealed record Released( PreviewKeyIdentity Key, long Timestamp ) : PreviewKeyChange;

    internal sealed record FocusCanceled : PreviewKeyChange;

    internal sealed record ApplicationDeactivated : PreviewKeyChange;
}
