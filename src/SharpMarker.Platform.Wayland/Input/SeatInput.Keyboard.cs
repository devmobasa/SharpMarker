using CursorShape;
using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using TextInputUnstable;

namespace SharpMarker.Platform.Wayland;

internal sealed partial class SeatInput
{
    public void OnKeymap( WlKeyboard.KeymapFormatEnum format, int fd, uint size )
    {
        StopRepeat( );
        var result = _layout.Load( ( uint ) format, fd, size );
        if ( result.Error is not null )
        {
            _logger.LogWarning( result.Error, "{Notice}", result.Feedback?.Diagnostic );
            _dispatch( new InputNotice( Now, result.Feedback! ) );
        }
    }

    public void OnEnter( uint serial, WlSurface surface, ReadOnlySpan<int> keys )
    {
        if ( surface != _surface.Surface )
        {
            return;
        }

        _drawingKeyboard.Focused = true;
        _dispatch( new HeldTabChanged( Now, _layout.HasHeldTab( keys ) ) );
        _surface.KeyboardFocus( true );
        _dispatch( new FocusChanged( Now, true, false, true ) );
        EnableText( _textRect, _surrounding, _textCaret, _textAnchor );
    }

    void WlKeyboard.IEvents.OnLeave( uint serial, WlSurface surface )
    {
        if ( surface != _surface.Surface )
        {
            return;
        }

        StopRepeat( );
        var reclaim = _drawingKeyboard.Focused && IsPointingAtOverlay( ) && _drawingKeyboard.ReclaimAllowed( );
        _drawingKeyboard.Focused = false;
        _dispatch( new HeldTabChanged( Now, false ) );
        _layout.Current?.UpdateModifiers( 0, 0, 0, 0 );
        _surface.KeyboardFocus( false, reclaim );
        _ime?.Configure( null );
        if ( !_surface.HiddenForDialog )
        {
            _dispatch( new FocusChanged( Now, true, false, false ) );
        }
    }

    public void OnModifiers( uint serial, uint depressed, uint latched, uint locked, uint group ) =>
        _layout.Current?.UpdateModifiers( depressed, latched, locked, group );

    public void OnRepeatInfo( int rate, int delay )
    {
        _rate = Math.Clamp( rate, 0, 1000 );
        _delay = Math.Max( 0, delay );
        StopRepeat( );
    }

    public void OnKey( uint serial, uint time, uint key, WlKeyboard.KeyStateEnum state )
    {
        var repeated = ( uint ) state == 2;
        var pressed = state != WlKeyboard.KeyStateEnum.Released;
        if ( !pressed && _repeat?.Evdev == key )
        {
            StopRepeat( );
        }

        var layout = _layout.Current;
        if ( !_drawingKeyboard.Focused || !_surface.AcceptsInput )
        {
            return;
        }

        var chord = layout?.ResolveChord( key ) ?? new KeyChord( EvdevKeys.Resolve( key ), Modifiers.None );
        _surface.NotePress( pressed && !repeated );

        var input = new KeyEvent( Now, chord.Key, layout?.Text( key ) ?? "", pressed, repeated, chord.Modifiers ) { Symbol = layout?.Symbol( key ) };
        var owner = _owner( input );
        if ( !pressed || _ime?.Composing != true )
        {
            _dispatch( input );
        }

        if ( pressed )
        {
            _surface.Input( );
            StopRepeat( );
            if ( _rate > 0 && layout?.Repeats( key ) == true && _ime?.Composing != true )
            {
                _repeat = (key, input, owner);
                RepeatDeadline = Now + ( long ) (_delay / 1000d * _time.TimestampFrequency);
            }
        }
    }

    internal void Tick( )
    {
        if ( _repeat is not { } held )
        {
            return;
        }

        if ( !_drawingKeyboard.Focused || !_surface.AcceptsInput || _owner( held.Event ) != held.Owner )
        {
            StopRepeat( );

            return;
        }

        if ( RepeatDeadline is { } deadline && Now >= deadline )
        {
            RepeatDeadline = Now + Math.Max( 1, _time.TimestampFrequency / _rate );
            _dispatch( held.Event with { Timestamp = Now, Repeat = true } );
        }
    }

    private void StopRepeat( )
    {
        _repeat = null;
        RepeatDeadline = null;
    }

    internal DrawingKeyboardClaim DrawingKeyboard => _drawingKeyboard;

    /// <summary>A raw pointer leave takes effect immediately, even while its visual leave waits for a frame.</summary>
    internal bool IsPointingAtOverlay( ) =>
        (_entered && _leaving is null && _pointerSurface is { } surface && PlaceOf( surface ) is not null) ||
        FingerContact is not null || _tablet?.Tools.Any( tool => tool.IsOverOverlay ) == true;

    public void Dispose( )
    {
        _connection.SeatChanged -= Rebind;
        _pinch.Dispose( );
        _tablet?.Dispose( );
        _cursor?.Destroy( );
        _ime?.Dispose( );
        _layout.Dispose( );
        StopRepeat( );
    }
}
