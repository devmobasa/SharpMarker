using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using Tessera;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingsPage
{
    /// <summary>The notes keep at least this width beside the suggestion button before the button moves below them.</summary>
    private const double NotesMinWidth = 280;

    private readonly Action<string, string>? _revealSetting;

    private readonly StackPanel _suggestions = new( ) { Spacing = CompanionTheme.Unit, IsVisible = false };

    private Button? _suggestButton;

    /// <summary>
    /// The page's two notes, what shape drags do with keys and where a command with no key is, in muted lines with the shape-key
    /// suggestion beside them at its own width. When the notes would be left too narrow, the button moves below them.
    /// </summary>
    private void AddNotesAndShapeSuggestions( )
    {
        var text = _text.Keybindings.Drags;

        // suggestion
        var button = new Button { Name = DragKeybindingNames.Suggest, Content = text.SuggestKeys, Theme = CompanionTheme.Kit.SecondaryButton };
        _suggestButton = button;
        ToolTip.SetTip( button, text.SuggestHelp );
        button.Click += ( _, _ ) => ShowShapeSuggestions( );

        // notes
        var notes = new StackPanel { Spacing = CompanionTheme.Unit / 2 };
        notes.Children.Add( SettingsLayout.Note( text.ShapeDragHint ) );
        notes.Children.Add( SettingsLayout.Note( _text.Keybindings.NoKeyHint ) );

        View.Children.Add( new AdaptiveRow( notes, button ) { MinStartWidth = NotesMinWidth } );
        View.Children.Add( _suggestions );
        View.AddHandler( InputElement.KeyDownEvent, OnEscape, Avalonia.Interactivity.RoutingStrategies.Tunnel );
    }

    internal void RevealShapeSuggestions( )
    {
        if ( _suggestButton is { } button )
        {
            button.BringIntoView( );
            RowSpotlight.Show( button );
            button.Focus( );
        }
    }

    private void ShowShapeSuggestions( )
    {
        Enter( new KeybindingInteractionEvent.ShapeKeysSuggested( _document.Config ) );
        var model = Model( );
        _suggestions.Children.Clear( );
        foreach ( var suggestion in model.SuggestShapeKeys( ) )
        {
            var tool = _text.Commands.Entries[suggestion.Command].Label;
            var owners = suggestion.Owners.Select( id => _text.Commands.Entries[id].Label );
            var owner = suggestion.Owners.IsEmpty ? null : string.Join( _text.Keybindings.ListSeparator, owners );
            _suggestions.Children.Add( new TextBlock
            {
                Text = _text.Keybindings.Drags.Suggestion( tool, suggestion.Key, owner, suggestion.AlreadyBound ),
                TextWrapping = TextWrapping.Wrap
            } );
        }

        var apply = new Button
        {
            Name = DragKeybindingNames.Apply,
            Content = _text.Keybindings.Drags.ApplyKeys,
            Theme = CompanionTheme.Kit.SecondaryButton,
            IsEnabled = model.SuggestShapeKeys( ).Any( suggestion => suggestion.CanAssign )
        };
        var cancel = new Button { Content = _text.Keybindings.Drags.Cancel, Theme = CompanionTheme.Kit.GhostButton };
        apply.Click += ( _, _ ) => ApplyShapeSuggestions( );
        cancel.Click += ( _, _ ) => CloseShapeSuggestions( );
        _suggestions.Children.Add( new StackPanel { Orientation = Orientation.Horizontal, Spacing = CompanionTheme.Unit, Children = { apply, cancel } } );
        _suggestions.IsVisible = true;
        apply.Focus( );
    }

    private void ApplyShapeSuggestions( )
    {
        if ( !AreSuggestionsCurrent( ) )
        {
            ShowShapeSuggestions( );

            return;
        }

        Apply( Model( ).ApplyShapeKeys( ) );
        CloseShapeSuggestions( );
    }

    /// <summary>Whether the suggested shape keys show and were worked out from the draft as it is now.</summary>
    private bool AreSuggestionsCurrent( ) =>
        _interaction is KeybindingInteraction.SuggestingShapeKeys suggesting && ReferenceEquals( suggesting.Source, _document.Config );

    private void CloseShapeSuggestions( )
    {
        Enter( Ended );
        _suggestButton?.Focus( );
    }
}
