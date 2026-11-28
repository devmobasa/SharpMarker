using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class TouchSettingsTests
{
    [AvaloniaFact]
    public async Task RowsKeepTheirOrderAndEditableIndentedPrerequisites( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var gestures = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "touch", "gestures" ) );
            var pinch = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "touch", "touchpadPinch" ) );
            var undo = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "touch", "twoFingerTapUndo" ) );
            var redo = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "touch", "threeFingerTapRedo" ) );
            var drawing = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( "touch", "fingerDrawing" ) );
            var controls = window.GetVisualDescendants( ).OfType<Control>( ).Where( control =>
                control == pinch || control == gestures || control == undo || control == redo || control == drawing );
            Assert.Equal( [gestures, pinch, undo, redo, drawing], controls );
            Assert.False( gestures.IsChecked );
            Assert.True( pinch.IsChecked );
            Assert.Null( SettingsCatalog.Structure( "touch", "touchpadPinch" ).Requires );
            Assert.True( undo.IsChecked );
            Assert.False( redo.IsChecked );
            Assert.Equal( "unlessPenNearby", drawing.SelectedItem );
            Assert.Null( document.Config.Touch.Gestures );
            Assert.False( document.Dirty );

            foreach ( var key in new[] { "twoFingerTapUndo", "threeFingerTapRedo" } )
            {
                Assert.Equal( "gestures", SettingsCatalog.Structure( "touch", key ).Requires );
                var control = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "touch", key ) );
                Assert.True( control.IsEnabled );
                var note = AboutWindowTests.Find<TextBlock>( window, FieldNames.Of( "touch", key ) + StructureNames.NoteSuffix );
                Assert.True( note.IsVisible );
                Assert.Equal( "Used when Two-finger gestures is on", note.Text );
                Assert.Contains( control.GetVisualAncestors( ).OfType<Border>( ), row => row.Margin.Left == StructureNames.DependentIndent );
            }

            gestures.IsChecked = true;
            gestures.IsChecked = false;
            pinch.IsChecked = false;
            undo.IsChecked = false;
            redo.IsChecked = true;
            drawing.SelectedItem = "never";
            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( ).Config.Touch;
            Assert.False( saved.Gestures );
            Assert.False( saved.TouchpadPinch );
            Assert.False( saved.TwoFingerTapUndo );
            Assert.True( saved.ThreeFingerTapRedo );
            Assert.Equal( FingerDrawing.Never, saved.FingerDrawing );

            document.Update( config => config with { Touch = new( ) { Gestures = true } } );
            await document.ReloadAsync( discard: true );
            Assert.Equal( saved, document.Config.Touch );
            Assert.False( document.Dirty );
        }, section: "touch" );
    }

    [AvaloniaFact]
    public async Task ResetRestoresUntouchedNullAndDiscardRestoresTheSavedChoice( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var toggle = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "touch", "gestures" ) );
            toggle.IsChecked = true;
            Assert.True( await document.SaveAsync( ) );
            toggle.IsChecked = false;
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, FieldNames.Reset( FieldNames.Of( "touch", "gestures" ) ) ) );
            Assert.Null( document.Config.Touch.Gestures );

            await document.ReloadAsync( discard: true );
            Assert.True( document.Config.Touch.Gestures );
            Assert.False( document.Dirty );
            Assert.True( new ConfigurationStore( paths ).Load( ).Config.Touch.Gestures );
        }, section: "touch" );
    }

    [Theory]
    [InlineData( "touch" )]
    [InlineData( "pinch" )]
    [InlineData( "gesture" )]
    [InlineData( "finger" )]
    [InlineData( "触摸" )]
    [InlineData( "捏合" )]
    [InlineData( "手势" )]
    [InlineData( "手指" )]
    public void TouchIsSearchableInEnglishAndChinese( string query )
    {
        var text = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        var results = SettingsSearch.Find( new( ), query, text );

        Assert.Contains( results.SelectMany( group => group.Results ), result => result.Section == "touch" );
    }
}
