using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class QuickSettingsTests
{
    [AvaloniaFact]
    public async Task DragColourOffersThePickerAndNone( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var field = host.Find<ColorField>( "drawing_dragTools.left.dragColor" );
            SettingsWindowTests.Type( field.HexBox, "#123456" );
            Assert.Equal( "#123456", host.Document.Config.Drawing.DragTools.Left.DragColor );
            field.Popup.ShowAt( field );
            var panel = Assert.IsAssignableFrom<Control>( field.Popup.Content );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( panel, field.Name + ColorField.NoneSuffix ) );
            await AboutWindowTests.Settle( );
            Assert.Null( host.Document.Config.Drawing.DragTools.Left.DragColor );
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaTheory]
    [InlineData( "clickHighlight", "fillColor" )]
    [InlineData( "clickHighlight", "outlineColor" )]
    [InlineData( ConfiguratorSections.Overlay, "laserColor" )]
    public async Task ColourSettingsUseThePickerAndResetTheDraft( string section, string key )
    {
        await PresetsTestHost.Run( async host =>
        {
            var name = FieldNames.Of( section, key );
            var field = host.Find<ColorField>( name );
            var original = field.Text;
            host.TypeColor( name, "#12345678" );
            await AboutWindowTests.Settle( );
            Assert.Equal( "#12345678", field.Text );
            Assert.True( host.Document.Dirty );
            host.Click( FieldNames.Reset( name ) );
            Assert.Equal( original, field.Text );
        }, section: section );
    }

    [AvaloniaFact]
    public async Task ReturningToASectionRestoresItsScroll( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var page = host.Window.GetVisualDescendants( ).OfType<ScrollViewer>( )
                .Single( scroll => scroll.Content is StackPanel { Children.Count: > 1 } && scroll.Extent.Height > scroll.Viewport.Height );

            page.Offset = new Vector( 0, 320 );
            host.Window.UpdateLayout( );
            var offset = page.Offset;
            Assert.True( offset.Y > 0 );
            EditorTests.SelectSection( host.Window, "capture" );
            EditorTests.SelectSection( host.Window, SettingsCatalogNames.Drawing );
            await AboutWindowTests.Settle( );
            Assert.Equal( offset, page.Offset );
        }, section: SettingsCatalogNames.Drawing );
    }
}
