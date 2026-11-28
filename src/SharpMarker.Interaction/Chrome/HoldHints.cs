using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Chrome;

internal enum HoldHintKind
{
    None, Toolbar, Boards
}

/// <summary>Modifier holds observed at the existing owner-thread input entry point; never consumes or synthesizes input.</summary>
internal sealed class HoldHints( InteractionClock clock )
{
    internal const int DelayMs = 500;

    private readonly HashSet<KeyCode> _keys = [];

    private HoldHintKind _pending;

    private bool _blocked;

    internal HoldHintKind Shown { get; private set; }

    internal long? Deadline { get; private set; }

    internal bool Observe( InputEvent input, bool allowed )
    {
        var before = Shown;
        if ( input is FocusChanged or PointerLeft or PointerCanceled )
        {
            _keys.Clear( );
            Cancel( );
            _blocked = false;
        }
        else if ( input is KeyEvent key )
        {
            ObserveKey( key, allowed );
        }
        else if ( input is KeyHoldCanceled canceled )
        {
            EndKey( canceled.Key );
        }
        else if ( input is PointerButton { Pressed: true } or PointerMoved or Scrolled or TextCommit or TextPreedit )
        {
            Cancel( );
        }

        if ( !allowed )
        {
            Cancel( );
        }
        else if ( input is Tick tick && Deadline is { } due && tick.Timestamp >= due )
        {
            Shown = _pending;
            Deadline = null;
        }

        return before != Shown;
    }

    private void ObserveKey( KeyEvent key, bool allowed )
    {
        if ( key.Repeat )
        {
            if ( !IsHintModifier( key.Key ) )
            {
                Cancel( );
            }

            return;
        }

        if ( !key.Pressed )
        {
            EndKey( key.Key );

            return;
        }

        _keys.Add( key.Key );
        if ( !HasControl )
        {
            Cancel( );
            _blocked = false;

            return;
        }

        if ( !IsHintModifier( key.Key ) )
        {
            Cancel( );

            return;
        }

        if ( _blocked )
        {
            Cancel( );

            return;
        }

        if ( !allowed || HasOtherKeys( ) || (key.Mods & (Modifiers.Alt | Modifiers.Super)) != Modifiers.None )
        {
            ClearPending( );

            return;
        }

        Shown = HoldHintKind.None;
        _pending = HasShift ? HoldHintKind.Boards : HoldHintKind.Toolbar;
        Deadline = clock.After( key.Timestamp, TimeSpan.FromMilliseconds( DelayMs ) );
    }

    private void EndKey( KeyCode key )
    {
        _keys.Remove( key );
        Cancel( );
        _blocked = HasControl && _blocked;
    }

    private bool HasControl => _keys.Contains( LocalNames.ControlLeft ) || _keys.Contains( LocalNames.ControlRight );

    private bool HasShift => _keys.Contains( LocalNames.ShiftLeft ) || _keys.Contains( LocalNames.ShiftRight );

    private bool HasOtherKeys( )
    {
        foreach ( var key in _keys )
        {
            if ( !IsHintModifier( key ) && !(key == KeyCode.F3 && HasShift) )
            {
                return true;
            }
        }

        return false;
    }

    private void Cancel( )
    {
        ClearPending( );
        _blocked = HasControl;
    }

    private void ClearPending( )
    {
        Shown = HoldHintKind.None;
        _pending = HoldHintKind.None;
        Deadline = null;
    }

    private static bool IsHintModifier( KeyCode key ) => IsControl( key ) || IsShift( key );

    private static bool IsControl( KeyCode key ) => key is LocalNames.ControlLeft or LocalNames.ControlRight;

    private static bool IsShift( KeyCode key ) => key is LocalNames.ShiftLeft or LocalNames.ShiftRight;
}

file static class LocalNames
{
    internal const KeyCode ControlLeft = ( KeyCode ) 0xffe3;

    internal const KeyCode ControlRight = ( KeyCode ) 0xffe4;

    internal const KeyCode ShiftLeft = ( KeyCode ) 0xffe1;

    internal const KeyCode ShiftRight = ( KeyCode ) 0xffe2;
}
