using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;

namespace Wayscriber.Platform.Wayland;

/// <summary>The seat's keyboard: its keymap and modifiers, key repeat, the drawing keyboard's focus and the text input that follows it.</summary>
/// <param name="surface">The overlay's surface with the keyboard, until <see cref="ReplaceSurface"/> or <see cref="Activate"/> names another.</param>
/// <param name="isPointingAtOverlay">Whether the mouse, a finger or a pen is over the overlay, which lets a lost keyboard be claimed again.</param>
internal sealed class SeatKeyboard : WlKeyboard.IEvents, IDisposable
{
    private readonly WaylandConnection _connection;

    private readonly Action<InputEvent> _dispatch;

    private readonly Func<KeyEvent, KeyboardOwner> _owner;

    private readonly Func<bool> _isPointingAtOverlay;

    private readonly TimeProvider _clock;

    private readonly ILogger _logger;

    private readonly WheelReplay? _wheelReplay;

    internal SeatKeyboard( WaylandConnection connection, OverlaySurface surface, Action<InputEvent> dispatch, Func<KeyEvent, KeyboardOwner> owner,
        Func<bool> isPointingAtOverlay, TimeProvider clock, ILogger logger, WheelReplay? wheelReplay = null )
    {
        _connection = connection;
        _surface = surface;
        _dispatch = dispatch;
        _owner = owner;
        _isPointingAtOverlay = isPointingAtOverlay;
        _clock = clock;
        _logger = logger;
        _wheelReplay = wheelReplay;
        if ( _wheelReplay is not null )
        {
            _wheelReplay.DeferredKeyboardLeave = LeaveSurface;
        }
    }

    private const uint RepeatedKeyState = 2;

    /// <summary>The modifiers that make a press a shortcut rather than typing.</summary>
    private const Modifiers ShortcutModifiers = Modifiers.Ctrl | Modifiers.Alt | Modifiers.Super;

    private const int MaximumRepeatRate = 1000;

    private const double MillisecondsPerSecond = 1000d;

    private readonly KeyboardLayoutLoader _layout = new( );

    private readonly ComposeSequence _compose = new( );

    /// <summary>The keys held down whose press continued a dead-key sequence. Their repeats and releases are no shortcuts either.</summary>
    private readonly HashSet<uint> _composedKeys = [];

    private OverlaySurface _surface;

    private WlKeyboard? _keyboard;

    private ImeInput? _ime;

    private Rect2? _textRect;

    private string _surrounding = "";

    private int _textCaret = -1;

    private int _textAnchor = -1;

    private int _rate;

    private int _delay;

    private (uint Evdev, KeyEvent Event, KeyboardOwner Owner)? _repeat;

    internal DrawingKeyboardClaim Drawing { get; } = new( );

    internal long? RepeatDeadline { get; private set; }

    internal Modifiers Mods => _layout.Current?.Modifiers ?? Modifiers.None;

    private long Now => _clock.GetTimestamp( );

    /// <summary>Follows the connection's keyboard, which comes and goes with the seat's capabilities.</summary>
    internal void Rebind( )
    {
        if ( _keyboard == _connection.Keyboard )
        {
            return;
        }

        _wheelReplay?.ResetKeyboard( );
        StopRepeat( );
        Drawing.Focused = false;
        ForgetHeldKeys( );
        _keyboard = _connection.Keyboard;
        ForgetTextInput( );

        if ( _keyboard is null )
        {
            _dispatch( new FocusChanged( Now, true, false, false ) );

            return;
        }

        _keyboard.Events = this;
        BindTextInput( );
    }

    /// <summary>Keeps the keymap but forgets the focus, the modifiers and the text input of the retired surface.</summary>
    internal void ReplaceSurface( OverlaySurface replacement )
    {
        _wheelReplay?.ResetKeyboard( );
        ForgetTextInput( );
        _surface = replacement;
        Drawing.Focused = false;
        ForgetHeldKeys( );

        if ( _keyboard is not null )
        {
            BindTextInput( );
        }
    }

    /// <summary>The keyboard and text input move to another of the overlay's surfaces, whose enter follows.</summary>
    internal void Activate( OverlaySurface next )
    {
        _wheelReplay?.ResetKeyboard( );
        _surface = next;
        Drawing.Focused = false;
        ForgetHeldKeys( );
        _ime?.Retarget( next.Surface );
    }

    /// <summary>No modifier and no unfinished dead key outlives the focus that it was pressed under.</summary>
    private void ForgetHeldKeys( )
    {
        _layout.Current?.UpdateModifiers( 0, 0, 0, 0 );
        _compose.Reset( );
        _composedKeys.Clear( );
    }

    private void BindTextInput( )
    {
        if ( _connection is { TextInputs: not null, Seat: not null } )
        {
            _ime = new( _connection.TextInputs.GetTextInput( _connection.Seat ), _surface.Surface, DispatchFromInputMethod, _clock );
        }
    }

    /// <summary>Text from an input method takes the place of an unfinished dead key.</summary>
    private void DispatchFromInputMethod( InputEvent input )
    {
        _compose.Reset( );
        _dispatch( input );
    }

    private void ForgetTextInput( )
    {
        _ime?.Dispose( );
        _ime = null;
    }

    internal void EnableText( Rect2? rect, string surrounding = "", int caret = -1, int anchor = -1 )
    {
        if ( rect is null )
        {
            _compose.Reset( );
        }

        _textRect = rect;
        _surrounding = surrounding;
        _textCaret = caret;
        _textAnchor = anchor;
        _ime?.Configure( Drawing.Focused && _surface.AcceptsInput ? rect : null, surrounding, caret: caret, anchor: anchor );
    }

    public void OnKeymap( WlKeyboard.KeymapFormatEnum format, int fd, uint size )
    {
        StopRepeat( );
        _compose.Reset( );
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

        if ( _wheelReplay?.TryTakeEchoKeyboardEnter( ) == true )
        {
            return;
        }

        Drawing.Focused = true;
        _dispatch( new HeldTabChanged( Now, _layout.HasHeldTab( keys ) ) );
        _surface.KeyboardFocus( true );
        _dispatch( new FocusChanged( Now, true, false, true ) );
        EnableText( _textRect, _surrounding, _textCaret, _textAnchor );
    }

    public void OnLeave( uint serial, WlSurface surface )
    {
        if ( surface != _surface.Surface )
        {
            return;
        }

        if ( _wheelReplay?.TryDeferKeyboardLeave( ) == true )
        {
            return;
        }

        LeaveSurface( );
    }

    private void LeaveSurface( )
    {
        StopRepeat( );
        var reclaim = Drawing.Focused && _isPointingAtOverlay( ) && Drawing.ReclaimAllowed( );
        Drawing.Focused = false;
        _dispatch( new HeldTabChanged( Now, false ) );
        ForgetHeldKeys( );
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
        _rate = Math.Clamp( rate, 0, MaximumRepeatRate );
        _delay = Math.Max( 0, delay );
        StopRepeat( );
    }

    public void OnKey( uint serial, uint time, uint key, WlKeyboard.KeyStateEnum state )
    {
        var repeated = ( uint ) state == RepeatedKeyState;
        var pressed = state != WlKeyboard.KeyStateEnum.Released;
        if ( !pressed && _repeat?.Evdev == key )
        {
            StopRepeat( );
        }

        var layout = _layout.Current;
        if ( !Drawing.Focused || !_surface.AcceptsInput )
        {
            return;
        }

        var chord = layout?.ResolveChord( key ) ?? new KeyChord( EvdevKeys.Resolve( key ), Modifiers.None );
        _surface.NotePress( pressed && !repeated );

        var input = new KeyEvent( Now, chord.Key, layout?.Text( key ) ?? "", pressed, repeated, chord.Modifiers ) { Symbol = layout?.Symbol( key ) };
        var composed = Compose( key, input, layout );
        var keyOwner = _owner( composed );
        if ( !pressed || _ime?.Composing != true )
        {
            _dispatch( composed );
        }

        if ( pressed )
        {
            _surface.Input( );
            StopRepeat( );
            if ( _rate > 0 && layout?.Repeats( key ) == true && _ime?.Composing != true && !_compose.IsOpen )
            {
                HoldRepeat( key, input with { Key = composed.Key }, keyOwner );
            }
        }
    }

    /// <summary>
    /// A key in a text field may be part of a dead-key sequence. The keys after the first are then no shortcuts, and the last one types the
    /// composed text; held down, it repeats its own.
    /// </summary>
    private KeyEvent Compose( uint key, KeyEvent input, KeyboardLayout? layout )
    {
        if ( !input.Pressed )
        {
            return _composedKeys.Remove( key ) ? input with { Key = KeyCode.None } : input;
        }

        if ( input.Repeat )
        {
            return ComposedRepeat( key, input );
        }

        _composedKeys.Remove( key );
        if ( layout is null || _textRect is null || _ime?.Composing == true )
        {
            return input;
        }

        if ( (input.Mods & ShortcutModifiers) != Modifiers.None )
        {
            _compose.Reset( );

            return input;
        }

        return FeedSequence( key, input, layout.ActivePress( key ).Symbol );
    }

    private KeyEvent ComposedRepeat( uint key, KeyEvent input )
    {
        var repeat = _composedKeys.Contains( key ) ? input with { Key = KeyCode.None } : input;

        return _compose.IsOpen ? repeat with { Text = "" } : repeat;
    }

    private KeyEvent FeedSequence( uint key, KeyEvent input, uint keysym )
    {
        var step = _compose.Feed( keysym, out var text );
        if ( step is ComposeStep.Continued or ComposeStep.Completed )
        {
            _composedKeys.Add( key );

            return input with { Key = KeyCode.None, Text = text };
        }

        return step == ComposeStep.Started ? input with { Text = "" } : input;
    }

    private void HoldRepeat( uint key, KeyEvent input, KeyboardOwner keyOwner )
    {
        _repeat = (key, input, keyOwner);
        RepeatDeadline = Now + ( long ) (_delay / MillisecondsPerSecond * _clock.TimestampFrequency);
    }

    internal void Tick( )
    {
        if ( _repeat is not { } held )
        {
            return;
        }

        if ( !Drawing.Focused || !_surface.AcceptsInput || _owner( held.Event ) != held.Owner )
        {
            StopRepeat( );

            return;
        }

        if ( RepeatDeadline is { } deadline && Now >= deadline )
        {
            RepeatDeadline = Now + Math.Max( 1, _clock.TimestampFrequency / _rate );
            _dispatch( held.Event with { Timestamp = Now, Repeat = true } );
        }
    }

    internal void StopRepeat( )
    {
        _repeat = null;
        RepeatDeadline = null;
    }

    public void Dispose( )
    {
        _ime?.Dispose( );
        _compose.Dispose( );
        _layout.Dispose( );
        StopRepeat( );
    }
}
