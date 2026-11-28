using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;

namespace SharpMarker.Configurator;

/// <summary>Installs the window's keyboard shortcuts and the selection rule shared by all Settings text fields.</summary>
internal static class SettingsInput
{
    private static readonly ConditionalWeakTable<TextInputMethodClient, SelectionClient> Clients = [];

    static SettingsInput( )
    {
        // Avalonia must register its TextBox client first, so this handler adapts the client it supplies.
        RuntimeHelpers.RunClassConstructor( typeof( TextBox ).TypeHandle );
        InputElement.TextInputMethodClientRequestedEvent.AddClassHandler<TextBox>( OnClientRequested, RoutingStrategies.Bubble );
    }

    internal static void Listen( EditorWindow window, EventHandler<KeyEventArgs> shortcut ) => window.AddHandler( InputElement.KeyDownEvent, shortcut );

    private static void OnClientRequested( TextBox box, TextInputMethodClientRequestedEventArgs args )
    {
        var client = args.Client;
        if ( client is not null and not SelectionClient )
        {
            args.Client = Clients.GetValue( client, _ => new SelectionClient( box, client ) );
        }
    }

    /// <summary>Leaves Avalonia in charge of editing, shaping and input-method state, deleting a selection before it shapes preedit.</summary>
    private sealed class SelectionClient : TextInputMethodClient
    {
        private readonly TextBox _box;

        private readonly TextInputMethodClient _inner;

        internal SelectionClient( TextBox box, TextInputMethodClient inner )
        {
            _box = box;
            _inner = inner;

            inner.TextViewVisualChanged += ( _, _ ) => RaiseTextViewVisualChanged( );
            inner.CursorRectangleChanged += ( _, _ ) => RaiseCursorRectangleChanged( );
            inner.SurroundingTextChanged += ( _, _ ) => RaiseSurroundingTextChanged( );
            inner.SelectionChanged += ( _, _ ) => RaiseSelectionChanged( );
            inner.ResetRequested += ( _, _ ) => RequestReset( );
            inner.InputPaneActivationRequested += ( _, _ ) => RaiseInputPaneActivationRequested( );
        }

        public override Visual TextViewVisual => _inner.TextViewVisual;

        public override bool SupportsPreedit => _inner.SupportsPreedit;

        public override bool SupportsSurroundingText => _inner.SupportsSurroundingText;

        public override string SurroundingText => _inner.SurroundingText;

        public override Rect CursorRectangle => _inner.CursorRectangle;

        public override TextSelection Selection
        {
            get => _inner.Selection;
            set => _inner.Selection = value;
        }

        public override void SetPreeditText( string? preeditText ) => SetPreeditText( preeditText, null );

        public override void SetPreeditText( string? preeditText, int? cursorPos )
        {
            if ( HasSelectionToReplace( preeditText ) )
            {
                // SelectedText uses Avalonia's edit and undo path; assigning Text would clear its undo history.
                _box.SelectedText = "";
            }

            _inner.SetPreeditText( preeditText, cursorPos );
        }

        public override void ExecuteContextMenuAction( ContextMenuAction action ) => _inner.ExecuteContextMenuAction( action );

        private bool HasSelectionToReplace( string? preeditText ) =>
            !string.IsNullOrEmpty( preeditText ) && !_box.IsReadOnly && _box.SelectionStart != _box.SelectionEnd;
    }
}
