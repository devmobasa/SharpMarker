using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class DragToolsSettingsTests
{
    [AvaloniaFact]
    public async Task DrawingPageEditsFlatToolsAndButtonToolsAndColoursAndResetsThem( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var shift = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "shiftDragTool" ) );
            var right = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "dragTools" ) + ".right.dragTool" );
            var color = AboutWindowTests.Find<ColorField>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "dragTools" ) + ".right.dragColor" ).HexBox;
            Assert.Equal( "Line", shift.SelectedItem );
            Assert.Equal( "default", right.SelectedItem );
            Assert.DoesNotContain( "default", shift.Items.Cast<string>( ) );
            Assert.DoesNotContain( "FreeformPolygon", right.Items.Cast<string>( ) );
            shift.SelectedItem = "Eraser";
            right.SelectedItem = "ShapePen";
            SettingsWindowTests.Type( color, "#409cff" );

            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( );
            Assert.Empty( saved.Issues );
            Assert.Equal( DragTool.Eraser, saved.Config.Drawing.ShiftDragTool );
            Assert.Equal( DragTool.ShapePen, saved.Config.Drawing.DragTools.Right.DragTool );
            Assert.Equal( "#409cff", saved.Config.Drawing.DragTools.Right.DragColor );
            AboutWindowTests.Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "dragTools" ) ) )
                .RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( Button.ClickEvent ) );

            Assert.Equal( "default", right.SelectedItem );
            Assert.Equal( "", color.Text );
            Assert.Equal( DragTool.Eraser, document.Config.Drawing.ShiftDragTool );
        }, section: SettingsCatalogNames.Drawing );
    }

    [Theory]
    [InlineData( "drag", "shiftDragTool" )]
    [InlineData( "button", "dragTools" )]
    public void SearchFindsTheMappingControls( string query, string key )
    {
        var matches = SettingsSearch.Find( new AppConfig( ), query, text: ConfiguratorText.English ).SelectMany( group => group.Results );

        Assert.Contains( matches, item => item.Section == "drawing" && item.Key == key );
    }

    [AvaloniaFact]
    public async Task ModifierChoicesTakeKeysAndButtonColoursTakeTypingAfterAClick( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.OpenSetting( window, SettingsCatalogNames.Drawing, "shiftDragTool" );
            var shift = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "shiftDragTool" ) );
            shift.BringIntoView( );
            window.UpdateLayout( );
            shift.Focus( );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyPress( Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null );
            window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            Assert.Equal( DragTool.Arrow, document.Config.Drawing.ShiftDragTool );

            var field = AboutWindowTests.Find<ColorField>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "dragTools" ) + ".left.shiftDragColor" );
            field.BringIntoView( );
            window.UpdateLayout( );
            Assert.True( field.Focus( ) );
            window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            Assert.True( field.Popup.IsOpen );
            SettingsWindowTests.Type( field.HexBox, "#409cff" );
            Assert.Equal( "#409cff", document.Config.Drawing.DragTools.Left.ShiftDragColor );
            field.HexBox.RaiseEvent( new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape } );
            Assert.False( field.Popup.IsOpen );
            Assert.True( field.IsFocused );
            Assert.True( await document.SaveAsync( ) );
        }, section: SettingsCatalogNames.Drawing );
    }
}
