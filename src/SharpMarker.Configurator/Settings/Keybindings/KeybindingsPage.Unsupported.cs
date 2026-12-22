using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingsPage
{
    /// <summary>The card of keybinding entries the editor cannot show as rows, each with a Remove button.</summary>
    private Border? Unsupported( )
    {
        var rows = new StackPanel( );
        foreach ( var id in _document.Config.Keybindings.Keys.Where( id => !IsBindable( id ) ) )
        {
            var remove = new Button
            {
                Name = KeybindingNames.Remove + id.Value,
                Content = _text.Keybindings.Remove,
                Theme = CompanionTheme.Kit.SecondaryButton,
                Height = SettingsTheme.ControlHeight,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            remove.Click += ( _, _ ) =>
            {
                _document.Update( config =>
                    config with { Keybindings = config.Keybindings.Remove( id ), KeybindingOrder = config.KeybindingOrder.Remove( id ) } );

                _removed( );
            };

            var known = CommandSpecifications.ById.ContainsKey( id );
            var labels = SettingsLayout.Labels( _text.Keybindings.UnsupportedTitleFor( id.Value ),
                known ? _text.Keybindings.UnsupportedKnown : _text.Keybindings.UnsupportedUnknown );

            rows.Children.Add( SettingsLayout.Row( labels, SettingsLayout.Labelled( remove, _text.Keybindings.RemoveItem( id.Value ) ) ) );
        }

        if ( rows.Children.Count == 0 )
        {
            return null;
        }

        SettingsLayout.Separate( rows );

        return SettingsLayout.Card( rows );
    }

    /// <summary>An entry that has no row is shown by the button that removes it.</summary>
    private void RevealUnsupported( CommandId id )
    {
        var remove = View
            .GetLogicalDescendants( )
            .OfType<Button>( )
            .FirstOrDefault( button => button.Name == KeybindingNames.Remove + id.Value );

        if ( remove?.Parent is Control row )
        {
            PageScroll.BringIntoView( row );
            remove.Focus( );
            RowSpotlight.Show( row );
        }
    }

    /// <summary>Whether the entry names a command that takes keys, which the editor shows as a row.</summary>
    private static bool IsBindable( CommandId id ) => CommandSpecifications.ById.TryGetValue( id, out var command ) && command.Bindable;
}
