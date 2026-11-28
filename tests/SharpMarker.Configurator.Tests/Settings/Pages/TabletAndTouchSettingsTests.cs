using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class TabletAndTouchSettingsTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CombinedPageRendersBothSectionsInTheirOwnLanguage( bool chinese )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        var name = chinese ? "settings-tablet-touch-zh" : "settings-tablet-touch";
        await SettingsScreenshotTests.Render( name, ( window, _ ) =>
        {
            EditorTests.SelectSection( window, "tablet" );
            Assert.Equal( chinese ? "数位板与触摸" : "Tablet and touch", AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text );
            var fields = window
                .GetVisualDescendants( )
                .OfType<Control>( )
                .Where( control => control is CheckBox or NumericUpDown or ComboBox && IsField( control.Name ) );
            Assert.Equal( ["tablet_enabled", "tablet_pressure", "tablet_minimumWidth", "tablet_autoEraser",
                "touch_gestures", "touch_touchpadPinch", "touch_twoFingerTapUndo", "touch_threeFingerTapRedo", "touch_fingerDrawing"],
                fields.Select( control => control.Name ) );
            Assert.Contains( window.GetVisualDescendants( ).OfType<TextBlock>( ), block => block.Text == (chinese ? "触摸" : "Touch") );

            var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage );
            Assert.Contains( page.GetVisualDescendants( ).OfType<TextBlock>( ), block => block.Text == (chinese ? "数位板" : "Tablet") );
            Assert.DoesNotContain( page.GetVisualDescendants( ).OfType<TextBlock>( ), block =>
                block.IsEffectivelyVisible && block.Text == (chinese ? "常规" : "General") );

            return Task.CompletedTask;
        }, text: text );
    }

    [AvaloniaFact]
    public async Task PageResetIncludesBothSectionsAndFieldResetKeepsTheOtherSection( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var tablet = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "tablet", "enabled" ) );
            var gestures = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "touch", "gestures" ) );
            tablet.IsChecked = true;
            gestures.IsChecked = true;
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, FieldNames.Reset( FieldNames.Of( "touch", "gestures" ) ) ) );
            Assert.True( document.Config.Tablet.Enabled );
            Assert.Null( document.Config.Touch.Gestures );
            gestures.IsChecked = true;
            var summary = SettingsChangeSummary.Of( new ConfigSnapshot( document.Config ) );
            Assert.Equal( 2, summary.InSection( "tablet" ) );
            Assert.Equal( 2, summary.Total );

            Assert.True( await document.SaveAsync( ) );
            document.Update( config => config with { Tablet = new( ), Touch = new( ) } );
            Assert.True( await document.ReloadAsync( discard: true ) );
            Assert.True( document.Config.Tablet.Enabled );
            Assert.True( document.Config.Touch.Gestures );
            window.Rebuild( );
            var reset = AboutWindowTests.Find<Button>( window, EditorNames.ResetPage( "tablet" ) );
            Assert.True( reset.IsEnabled );
            AboutWindowTests.Click( reset );
            var confirm = window.GetVisualDescendants( ).OfType<Button>( ).Single( button =>
                button.IsEffectivelyVisible && Equals( button.Content, ConfiguratorText.English.Controls.Reset ) );
            AboutWindowTests.Click( confirm );
            Assert.Null( document.Config.Tablet.Enabled );
            Assert.Null( document.Config.Touch.Gestures );
            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( ).Config;
            Assert.Null( saved.Tablet.Enabled );
            Assert.Null( saved.Touch.Gestures );
        }, section: "tablet" );
    }

    [AvaloniaTheory]
    [InlineData( "touch" )]
    [InlineData( "pinch" )]
    [InlineData( "gesture" )]
    [InlineData( "finger" )]
    [InlineData( "触摸" )]
    [InlineData( "捏合" )]
    [InlineData( "手势" )]
    [InlineData( "手指" )]
    public async Task SearchOpensTheOwningPageAndFocusesTheOriginalTouchField( string query )
    {
        var text = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        await SettingsWindowTests.WithText( text, ( window, document, _ ) =>
        {
            var groups = SettingsSearch.Find( document.Config, query, text );
            var group = groups.Single( candidate => candidate.Section == "tablet" );
            Assert.Equal( "数位板与触摸", group.Title );
            var result = group.Results.First( item => item.Section == "touch" && item.Kind == SearchKind.Setting );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch ), query );
            window.UpdateLayout( );
            var link = AboutWindowTests.Find<Button>( window, SearchResultsView.ResultName( result.Kind, result.Section, result.Key ) );
            AboutWindowTests.Click( link );
            window.UpdateLayout( );
            Assert.Equal( "数位板与触摸", AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text );
            var field = AboutWindowTests.Find<Control>( window, FieldNames.Of( "touch", result.Key ) );
            Assert.True( field.IsEffectivelyVisible );
            Assert.Same( field, window.FocusManager!.GetFocusedElement( ) );
            Assert.Contains( field.GetVisualAncestors( ).OfType<Border>( ), row => RowSpotlight.IsShown( row ) );

            return Task.CompletedTask;
        }, section: "tablet" );
    }

    private static bool IsField( string? name ) => name is not null &&
        (name.StartsWith( "tablet_", StringComparison.Ordinal ) || name.StartsWith( "touch_", StringComparison.Ordinal ));
}
