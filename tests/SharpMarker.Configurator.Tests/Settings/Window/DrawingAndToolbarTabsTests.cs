using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The Drawing page in tabs, ink and text, shapes and the eraser, history and replays, and the drag tools, with its preview on the ink and
/// shapes tabs only; and the Toolbar page in tabs, its look with the layouts grid, its contents, and where it sits.
/// </summary>
public sealed class DrawingAndToolbarTabsTests
{
    private static ToggleButton Tab( Window window, string section, string tab ) =>
        AboutWindowTests.Find<ToggleButton>( window, GeneratedSettingsPage.TabName( section, tab ) );

    private static bool IsCardShown( Window window, string section, string group ) =>
        AboutWindowTests.Find<Control>( window, StructureNames.CardPrefix + section + NameParts.Separator + group ).IsEffectivelyVisible;

    private static void Click( Button button ) => button.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );

    /// <summary>
    /// The Drawing page opens on Ink & text with the preview; History & replay hides the preview, which sits below the tabs, so the tabs stay
    /// where they are.
    /// </summary>
    [AvaloniaFact]
    public async Task TheDrawingPreviewShowsOnTheInkAndShapesTabsBelowTheTabs( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var preview = AboutWindowTests.Find<Control>( window, StylePreviewNames.Card );
            var strip = AboutWindowTests.Find<Control>( window, StructureNames.TabPrefix + SettingsCatalogNames.Drawing );
            var top = strip.TranslatePoint( default, window )!.Value.Y;

            Assert.True( Tab( window, SettingsCatalogNames.Drawing, SettingsTabNames.Ink ).IsChecked );
            Assert.True( preview.IsEffectivelyVisible );
            Assert.True( IsCardShown( window, SettingsCatalogNames.Drawing, StructureNames.Text ) );
            Assert.False( IsCardShown( window, SettingsCatalogNames.Drawing, StructureNames.Shapes ) );

            Click( Tab( window, SettingsCatalogNames.Drawing, SettingsTabNames.History ) );
            window.UpdateLayout( );

            Assert.False( preview.IsEffectivelyVisible );
            Assert.True( IsCardShown( window, SettingsCatalogNames.Drawing, StructureNames.Replay ) );
            Assert.Equal( top, strip.TranslatePoint( default, window )!.Value.Y );

            Click( Tab( window, SettingsCatalogNames.Drawing, SettingsTabNames.Shapes ) );
            window.UpdateLayout( );

            Assert.True( preview.IsEffectivelyVisible );
            Assert.True( IsCardShown( window, SettingsCatalogNames.Drawing, StructureNames.Recognition ) );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheDrawingPreviewRescalesWhenReturningToInkAndText( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            window.SetRenderScaling( 1 );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            var image = AboutWindowTests.Find<StylePreviewImage>( window, StylePreviewNames.Image( StylePreviewBoard.Whiteboard ) );
            var before = Assert.IsType<WriteableBitmap>( image.Source ).PixelSize;
            var logicalSize = image.Bounds.Size;

            Click( Tab( window, SettingsCatalogNames.Drawing, SettingsTabNames.History ) );
            window.UpdateLayout( );
            Assert.False( image.IsEffectivelyVisible );
            window.SetRenderScaling( 2 );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            Assert.Equal( before, Assert.IsType<WriteableBitmap>( image.Source ).PixelSize );

            Click( Tab( window, SettingsCatalogNames.Drawing, SettingsTabNames.Ink ) );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );

            Assert.True( image.IsEffectivelyVisible );
            Assert.Equal( logicalSize, image.Bounds.Size );
            Assert.Equal( new PixelSize( before.Width * 2, before.Height * 2 ), Assert.IsType<WriteableBitmap>( image.Source ).PixelSize );
            await ScreenshotScales.CaptureAll( window, "drawing-preview-after-hidden-scale-change" );
        } );
    }

    /// <summary>The preview, hidden on History & replay, is reached by search from there: the Ink & text tab opens with it.</summary>
    [AvaloniaFact]
    public async Task ThePreviewsSearchResultOpensATabThatShowsIt( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            Click( Tab( window, SettingsCatalogNames.Drawing, SettingsTabNames.History ) );

            SettingsSearchWindowTests.Search( window, "preview" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Setting, SettingsCatalogNames.Drawing, StylePreviewNames.Key ) ) );

            window.UpdateLayout( );

            Assert.True( Tab( window, SettingsCatalogNames.Drawing, SettingsTabNames.Ink ).IsChecked );
            Assert.True( AboutWindowTests.Find<Control>( window, StylePreviewNames.Card ).IsEffectivelyVisible );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ADragToolSearchResultOpensTheDragToolsTab( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );

            SettingsSearchWindowTests.Search( window, "shift drag" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Setting, SettingsCatalogNames.Drawing, "shiftDragTool" ) ) );

            window.UpdateLayout( );

            Assert.True( Tab( window, SettingsCatalogNames.Drawing, SettingsTabNames.Drag ).IsChecked );
            Assert.True( AboutWindowTests.Find<Control>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "shiftDragTool" ) ).IsEffectivelyVisible );

            await Task.CompletedTask;
        } );
    }

    /// <summary>The Toolbar page keeps its layouts grid on Appearance and its items on Contents, and search reaches each from the other.</summary>
    [AvaloniaFact]
    public async Task TheToolbarsLayoutsGridIsOnAppearanceAndItsItemsOnContents( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            var items = AboutWindowTests.Find<Control>( window, FieldNames.Of( SettingsCatalogNames.Toolbar, ToolbarLayoutSettings.ItemsKey ) );

            Assert.Equal( ["Appearance", "Contents", "Position & memory"], Titles( window ) );
            Assert.True( IsLayoutsGridShown( window ) );
            Assert.False( items.IsEffectivelyVisible );

            Click( Tab( window, SettingsCatalogNames.Toolbar, SettingsTabNames.Contents ) );
            window.UpdateLayout( );

            Assert.True( items.IsEffectivelyVisible );
            Assert.False( IsLayoutsGridShown( window ) );

            SettingsSearchWindowTests.Search( window, "shown in each layout" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Layout, ToolbarLayoutSettings.Section, ToolbarLayoutsSearch.CardKey ) ) );

            window.UpdateLayout( );

            Assert.True( Tab( window, SettingsCatalogNames.Toolbar, SettingsTabNames.Appearance ).IsChecked );
            Assert.True( IsLayoutsGridShown( window ) );

            await Task.CompletedTask;
        } );
    }

    private static string[] Titles( Window window ) =>
    [
        .. SettingsCatalog
            .TabsOf( SettingsCatalogNames.Toolbar )
            .Select( tab => (( StackPanel ) Tab( window, SettingsCatalogNames.Toolbar, tab ).Content!).Children.OfType<TextBlock>( ).Single( ).Text ?? "" )
    ];

    private static bool IsLayoutsGridShown( Window window ) => window
        .GetVisualDescendants( )
        .OfType<Control>( )
        .Single( control => control.Name == ToolbarNames.LayoutRow( "presets" ) )
        .IsEffectivelyVisible;
}
