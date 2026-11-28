using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SharpMarker.Configurator.Tests;

internal static class KeybindingMenuTestActions
{
    internal static MenuItem ResetAllItem( Window window )
    {
        var button = AboutWindowTests.Find<Button>( window, "keybindings_more" );
        var menu = Assert.IsType<MenuFlyout>( button.Flyout );

        return menu.Items.OfType<MenuItem>( ).Single( item => item.Name == KeybindingNames.ResetAll );
    }

    internal static void ResetAll( Window window )
    {
        var button = AboutWindowTests.Find<Button>( window, "keybindings_more" );
        var menu = Assert.IsType<MenuFlyout>( button.Flyout );
        menu.ShowAt( button );
        ResetAllItem( window ).RaiseEvent( new RoutedEventArgs( MenuItem.ClickEvent ) );
        menu.Hide( );
    }
}
