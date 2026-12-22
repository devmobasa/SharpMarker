using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator;

internal sealed partial class SettingMarker
{
    private readonly ContextMenu _menu = new( );

    private readonly MenuItem _menuReset = new( ) { IsEnabled = false };

    private void BuildMenu( ControlsText text, string defaultText, string key, Action reset )
    {
        _menuReset.Header = text.ResetDefault( defaultText );
        _menuReset.Click += ( _, _ ) => reset( );
        var copy = new MenuItem { Header = text.CopySettingKey };
        copy.Click += async ( _, _ ) => await SettingsClipboard.CopyAsync( Row, key );
        _menu.Items.Add( _menuReset );
        _menu.Items.Add( copy );
    }

    private void AttachMenu( )
    {
        if ( Row is not { } row )
        {
            return;
        }

        row.ContextMenu = _menu;
        ListenForMenuRequests( row );
    }

    internal void ListenForMenuRequests( Control row )
    {
        row.AddHandler( InputElement.KeyDownEvent, OnMenuKey, RoutingStrategies.Tunnel );
        row.AddHandler( Control.ContextRequestedEvent, ( _, args ) =>
        {
            if ( IsForTextUnderPointer( args ) )
            {
                return;
            }

            args.Handled = true;
            _menu.Open( Row );
        }, RoutingStrategies.Tunnel );
    }

    /// <summary>
    /// Whether the pointer asks for a text box's own menu, with Cut, Copy and Paste. A request from the keyboard has no position. It opens
    /// the setting's menu, which has no other key, while a text box has Ctrl+X, Ctrl+C and Ctrl+V.
    /// </summary>
    private static bool IsForTextUnderPointer( ContextRequestedEventArgs args ) =>
        args.Source is Visual source && source.FindAncestorOfType<TextBox>( includeSelf: true ) is not null && args.TryGetPosition( null, out _ );

    private void OnMenuKey( object? sender, KeyEventArgs args )
    {
        if ( args.Key == Key.Apps || args is { Key: Key.F10, KeyModifiers: KeyModifiers.Shift } )
        {
            args.Handled = true;
            _menu.Open( Row );
        }
    }
}

/// <summary>Clipboard writes from Settings menus, without propagating an unavailable desktop clipboard through an async event.</summary>
internal static class SettingsClipboard
{
    internal static async Task CopyAsync( Control? owner, string text )
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel( owner )?.Clipboard;
            if ( clipboard is not null )
            {
                await clipboard.SetTextAsync( text );
            }
        }
        // Windows reports a clipboard another program holds as a COM error once its own retries give up.
        catch ( Exception error ) when ( error is InvalidOperationException or IOException or NotSupportedException or ExternalException or TimeoutException )
        {
            if ( owner is not null )
            {
                ToolTip.SetTip( owner, error.Message );
            }
        }
    }
}
