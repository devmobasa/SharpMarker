using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator;

/// <summary>What the recorder tells whoever started it.</summary>
internal sealed record RecorderCallbacks( Action<string> Preview, Action<string> Recorded, Action<string> Refused, Action Cancelled );

/// <summary>
/// Takes the next chord pressed anywhere in the window before anything else sees it. Held modifiers preview as "Ctrl+Shift+…",
/// auto-repeat is ignored, the mouse's back and forward buttons record as MouseBack and MouseForward, Escape alone cancels,
/// a chord the syntax cannot bind is refused with its reason and recording goes on, and a click elsewhere, or the pill losing
/// focus, cancels.
/// </summary>
internal sealed class KeybindingRecorder
{
    private readonly KeybindingsText _text;

    private const string Ellipsis = "…";

    private readonly TopLevel _top;

    private readonly Control _pill;

    private readonly RecorderCallbacks _callbacks;

    private readonly HashSet<PhysicalKey> _down = [];

    internal KeybindingRecorder( TopLevel top, Control pill, RecorderCallbacks callbacks, KeybindingsText text )
    {
        _text = text;
        _top = top;
        _pill = pill;
        _callbacks = callbacks;
    }

    internal bool IsRecording { get; private set; }

    /// <summary>Starts listening. <paramref name="held"/> is a key still down from the press that started recording, whose repeats do not count.</summary>
    internal void Start( PhysicalKey? held )
    {
        Stop( );
        IsRecording = true;
        _down.Clear( );
        if ( held is { } key )
        {
            _down.Add( key );
        }

        _top.AddHandler( InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel );
        _top.AddHandler( InputElement.KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true );
        _top.AddHandler( InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true );
        _pill.LostFocus += OnLostFocus;
        _pill.DetachedFromVisualTree += OnDetached;
        _callbacks.Preview( _text.RecordingPrompt );
    }

    /// <summary>Stops listening without telling anyone.</summary>
    internal void Stop( )
    {
        if ( !IsRecording )
        {
            return;
        }

        IsRecording = false;
        _top.RemoveHandler( InputElement.KeyDownEvent, OnKeyDown );
        _top.RemoveHandler( InputElement.KeyUpEvent, OnKeyUp );
        _top.RemoveHandler( InputElement.PointerPressedEvent, OnPointerPressed );
        _pill.LostFocus -= OnLostFocus;
        _pill.DetachedFromVisualTree -= OnDetached;
    }

    internal void Cancel( )
    {
        if ( !IsRecording )
        {
            return;
        }

        Stop( );
        _callbacks.Cancelled( );
    }

    /// <summary>The preview for the modifiers held: "Ctrl+Shift+…", or the prompt when none is held.</summary>
    private string PreviewText( KeyModifiers modifiers )
    {
        var parts = new List<string>( 4 );
        if ( modifiers.HasFlag( KeyModifiers.Control ) )
        {
            parts.Add( "Ctrl" );
        }

        if ( modifiers.HasFlag( KeyModifiers.Shift ) )
        {
            parts.Add( "Shift" );
        }

        if ( modifiers.HasFlag( KeyModifiers.Alt ) )
        {
            parts.Add( "Alt" );
        }

        if ( modifiers.HasFlag( KeyModifiers.Meta ) )
        {
            parts.Add( "Super" );
        }

        if ( parts.Count == 0 )
        {
            return _text.RecordingPrompt;
        }

        parts.Add( Ellipsis );

        return string.Join( '+', parts );
    }

    private void OnKeyDown( object? sender, KeyEventArgs args )
    {
        args.Handled = true;
        if ( IsRepeat( args ) )
        {
            return;
        }

        if ( KeyChords.IsModifier( args.Key ) )
        {
            _callbacks.Preview( PreviewText( args.KeyModifiers ) );

            return;
        }

        if ( args is { Key: Key.Escape, KeyModifiers: KeyModifiers.None } )
        {
            Cancel( );

            return;
        }

        if ( !KeyChords.TryFormat( args.Key, args.KeyModifiers, PressedSymbols.Read( args ), out var chord, out var error ) )
        {
            _callbacks.Refused( _text.RecorderRefusal( _text.Problem( error! ) ) );

            return;
        }

        Stop( );
        _callbacks.Recorded( chord );
    }

    /// <summary>True for a key already down without a release in between, which is how the platform reports auto-repeat.</summary>
    private bool IsRepeat( KeyEventArgs args ) => args.PhysicalKey != PhysicalKey.None && !_down.Add( args.PhysicalKey );

    private void OnKeyUp( object? sender, KeyEventArgs args )
    {
        _down.Remove( args.PhysicalKey );
        if ( KeyChords.IsModifier( args.Key ) )
        {
            _callbacks.Preview( PreviewText( args.KeyModifiers & ~ModifierOf( args.Key ) ) );
        }
    }

    private static KeyModifiers ModifierOf( Key key ) => key switch
    {
        Key.LeftCtrl or Key.RightCtrl => KeyModifiers.Control,
        Key.LeftShift or Key.RightShift => KeyModifiers.Shift,
        Key.LeftAlt or Key.RightAlt => KeyModifiers.Alt,
        Key.LWin or Key.RWin => KeyModifiers.Meta,
        _ => KeyModifiers.None
    };

    private void OnPointerPressed( object? sender, PointerPressedEventArgs args )
    {
        if ( TryRecordSideButton( args ) )
        {
            return;
        }

        if ( args.Source is Visual source && (source == _pill || _pill.IsVisualAncestorOf( source )) )
        {
            return;
        }

        Cancel( );
    }

    /// <summary>The back and forward buttons of the mouse record as MouseBack and MouseForward, with the modifiers held, wherever they are pressed.</summary>
    private bool TryRecordSideButton( PointerPressedEventArgs args )
    {
        var token = KeyChords.MouseToken( args.GetCurrentPoint( _top ).Properties.PointerUpdateKind );
        if ( token is null )
        {
            return false;
        }

        args.Handled = true;
        if ( !KeyChords.TryFormatMouse( token, args.KeyModifiers, out var chord, out var error ) )
        {
            _callbacks.Refused( _text.RecorderRefusal( _text.Problem( error! ) ) );

            return true;
        }

        Stop( );
        _callbacks.Recorded( chord );

        return true;
    }

    private void OnLostFocus( object? sender, RoutedEventArgs args ) => Cancel( );

    private void OnDetached( object? sender, VisualTreeAttachmentEventArgs args ) => Stop( );
}
