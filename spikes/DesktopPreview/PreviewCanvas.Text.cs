using Avalonia.Input;
using Avalonia.Input.TextInput;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewCanvas
{
    private PreviewTextInputClient? _textClient;

    private bool _textClientActive;

    private void ProvideTextInputClient( object? sender, TextInputMethodClientRequestedEventArgs e )
    {
        if ( HasTextClient( ) )
        {
            _textClient ??= new( this, _session );
            _textClient.Update( _session.Controller.Router.TextInput );
            e.Client = _textClient;
            e.Handled = true;
        }
    }

    private bool HasTextClient( ) => CanAcceptInput && IsFocused && _session.Controller.Router.TextInput is { Caret: >= 0 };

    private void ResetTextInput( )
    {
        var client = _textClient;
        _textClient = null;
        _textClientActive = false;
        client?.Update( null );
        client?.Reset( );
        RaiseEvent( new TextInputMethodClientRequeryRequestedEventArgs { RoutedEvent = InputMethod.TextInputMethodClientRequeryRequestedEvent } );
    }

    private void RefreshTextInput( )
    {
        var active = HasTextClient( );
        if ( active )
        {
            _textClient ??= new( this, _session );
            _textClient.Update( _session.Controller.Router.TextInput );
        }

        if ( _textClientActive != active )
        {
            _textClientActive = active;
            if ( !active )
            {
                _textClient?.Reset( );
                _textClient?.Update( null );
            }

            RaiseEvent( new TextInputMethodClientRequeryRequestedEventArgs { RoutedEvent = InputMethod.TextInputMethodClientRequeryRequestedEvent } );
        }
    }

    private bool IsNativeTextKey( KeyEventArgs args )
    {
        if ( !HasTextClient( ) )
        {
            return false;
        }

        if ( args.Key is Avalonia.Input.Key.ImeProcessed or Avalonia.Input.Key.DeadCharProcessed or Avalonia.Input.Key.None )
        {
            return true;
        }

        if ( PreviewKeys.IsWindowsKey( args ) )
        {
            return IsWindowsLayoutText( args );
        }

        var modifiers = args.KeyModifiers & ~KeyModifiers.Shift;
        var optionTypes = args.ConsumedModifiers?.HasFlag( KeyModifiers.Alt ) ?? true;

        return modifiers == KeyModifiers.Alt && optionTypes && PreviewKeys.IsPrintableSymbol( args.KeyText ?? args.KeySymbol );
    }

    private static bool IsWindowsLayoutText( KeyEventArgs args )
    {
        var remaining = PreviewKeys.UnconsumedModifiers( args );
        var consumed = args.KeyModifiers & ~remaining;

        return !PreviewKeys.IsWindowsLeftControlAltLetter( args ) &&
               remaining is KeyModifiers.None or KeyModifiers.Shift &&
               (consumed & (KeyModifiers.Control | KeyModifiers.Alt)) != KeyModifiers.None &&
               PreviewKeys.IsPrintableSymbol( args.KeyText ?? args.KeySymbol );
    }
}
