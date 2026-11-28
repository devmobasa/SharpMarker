using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingRow
{
    /// <summary>Resolves the overlay launcher at copy time; tests supply a private fixture instead of reading the real home.</summary>
    internal Func<string> ResolveLauncher { private get; init; } = HyprlandBindText.InstalledLauncher;

    private void BuildMenu( )
    {
        var menu = new ContextMenu( );
        menu.Items.Add( BindItem( _text.CopyLuaBind, true ) );
        menu.Items.Add( BindItem( _text.CopyConfBind, false ) );
        Container.ContextMenu = menu;
        Container.AddHandler( InputElement.KeyDownEvent, ( _, args ) =>
        {
            if ( args.Key == Key.Apps || args is { Key: Key.F10, KeyModifiers: KeyModifiers.Shift } )
            {
                args.Handled = true;
                menu.Open( Container );
            }
        }, RoutingStrategies.Tunnel );
    }

    private MenuItem BindItem( string label, bool lua )
    {
        var item = new MenuItem { Header = label, IsEnabled = !Command.RequiresValue };
        if ( Command.RequiresValue )
        {
            item.Icon = new TextBlock { Text = "ⓘ" };
        }

        ToolTip.SetTip( item, Command.RequiresValue ? _text.BindNeedsValue : _text.SuperAdded );
        ToolTip.SetShowOnDisabled( item, true );
        item.Click += async ( _, _ ) =>
        {
            if ( Entry is { } entry && !Command.RequiresValue )
            {
                var bind = HyprlandBindText.ForCommand( Command, entry.Chords, lua, ResolveLauncher( ) );
                await SettingsClipboard.CopyAsync( Container, bind );
            }
        };

        return item;
    }
}
