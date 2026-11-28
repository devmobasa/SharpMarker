using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace SharpMarker.Configurator.Tests;

/// <summary>Drives the gallery's public controls, including the real flyout menu and in-place question.</summary>
internal static class BoardGalleryTestActions
{
    internal static void Select( Window window, string id ) =>
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, BoardsNames.GalleryPart( id, BoardsNames.Select ) ) );

    internal static MenuFlyout Menu( Window window, string id )
    {
        var button = AboutWindowTests.Find<Button>( window, BoardsNames.GalleryPart( id, BoardsNames.Menu ) );
        AboutWindowTests.Click( button );

        return Assert.IsType<MenuFlyout>( FlyoutBase.GetAttachedFlyout( button ) );
    }

    internal static void Invoke( Window window, string id, string action )
    {
        var menu = Menu( window, id );
        var item = menu.Items.OfType<MenuItem>( ).Single( item => item.Name == BoardsNames.GalleryPart( id, action ) );
        menu.Hide( );
        item.RaiseEvent( new RoutedEventArgs( MenuItem.ClickEvent ) );
        window.UpdateLayout( );
    }

    internal static void Delete( Window window, string id )
    {
        Invoke( window, id, BoardsNames.Remove );
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, BoardsNames.GalleryPart( id, BoardsNames.Remove ) + ConfirmAction.ConfirmSuffix ) );
        window.UpdateLayout( );
    }
}
