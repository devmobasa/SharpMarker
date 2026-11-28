using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class SettingsEditorLanguageTests
{
    [AvaloniaTheory]
    [InlineData( ConfiguratorSections.Boards, "add_board_template" )]
    [InlineData( "renderProfiles", "profile_add" )]
    public async Task ExtractedCardsAndValidationUseTheOpeningSnapshot( string section, string add )
    {
        await SettingsWindowTests.WithText( ConfiguratorTestText.Pseudo( ), async ( window, document, paths ) =>
        {
            Click( window, add );
            AssertSelected( Labels( window ), paths, document.Config );
            var identity = section == ConfiguratorSections.Boards ? "template_0_name" : "profile_0_id";
            var field = AboutWindowTests.Find<TextBox>( window, identity );
            SettingsWindowTests.Type( field, "" );
            window.UpdateLayout( );
            AssertSelected( Labels( window ), paths, document.Config );
            if ( section == ConfiguratorSections.Boards )
            {
                Selected( AutomationProperties.GetHelpText( field ) );
            }
            else
            {
                Selected( AboutWindowTests.Find<TextBlock>( window, "profile_0_problem" ).Text );
            }

            await Task.CompletedTask;
        }, section: section );
    }

    [AvaloniaFact]
    public async Task AboutUsesSelectedNamesHelpAndCopyFeedback( )
    {
        var window = new AboutWindow( BuildInfo.Parse( "0.1.0" ), _ => Task.CompletedTask, TimeSpan.FromSeconds( 5 ), ConfiguratorTestText.Pseudo( ) );
        window.Show( );
        try
        {
            Assert.StartsWith( "[!! ", window.Title, StringComparison.Ordinal );
            await window.CopyAsync( "value", null );
            window.UpdateLayout( );
            Assert.All( Labels( window ).Where( value => value is not ("Wayscriber" or "wayscriber.com" or "0.1.0") ), Selected );
            var copy = AboutWindowTests.Find<Button>( window, AboutNames.CopyDetails );
            Assert.Equal( "about_copy_details", copy.Name );
            Selected( AutomationProperties.GetName( AboutWindowTests.Find<Button>( window, AboutNames.CopyVersion ) ) );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void SharedControlsKeepTheirIdentitiesWhileAccessibilityNamesAndHelpChange( )
    {
        var english = new ColorField( ConfiguratorText.English.Controls, "color", "Colour", true, _ => { } );
        var pseudo = new ColorField( ConfiguratorTestText.Pseudo( ).Controls, "color", "[!! Colour !!]", true, _ => { } );
        Assert.Equal( english.Name, pseudo.Name );
        Assert.Equal( english.HexBox.Name, pseudo.HexBox.Name );
        Assert.Equal( english.Swatches.Select( button => button.Name ), pseudo.Swatches.Select( button => button.Name ) );
        Assert.All( pseudo.Swatches, button => Selected( AutomationProperties.GetName( button ) ) );
        Assert.NotEqual( AutomationProperties.GetName( english.HexBox ), AutomationProperties.GetName( pseudo.HexBox ) );
        var window = new Window { Content = pseudo };
        window.Show( );
        try
        {
            pseudo.Popup.ShowAt( pseudo );
            SettingsWindowTests.Type( pseudo.HexBox, "invalid" );
            window.UpdateLayout( );
            var panel = Assert.IsAssignableFrom<Control>( pseudo.Popup.Content );
            Selected( AboutWindowTests.Find<TextBlock>( panel, "color_message" ).Text );
            Assert.All( Labels( panel ), Selected );
        }
        finally
        {
            pseudo.Close( );
            window.Close( );
        }

        var marker = new SettingMarker( ConfiguratorTestText.Pseudo( ).Controls, "field", "[!! Field !!]", "default", ( ) => { }, "field" );
        Selected( AutomationProperties.GetName( marker.ResetButton ) );
        Selected( Assert.IsType<string>( ToolTip.GetTip( marker.ResetButton ) ) );
        Assert.Equal( "reset_field", marker.ResetButton.Name );
    }

    [Fact]
    public void StoredNumbersAndMessageParametersStayInvariantUnderGermanCulture( )
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "de-DE" );
            var text = ConfiguratorText.English;
            Assert.Equal( "1.5 %", text.Editor.Percent( 1.5 ) );
            Assert.Equal( "1.25x", text.Editor.AdjacentUnit( 1.25, "x" ) );
            Assert.Equal( "1.5 px", text.Editor.Pixels( "1.5" ) );
            Assert.Equal( "Reset 1000 settings?", text.Controls.ResetQuestion( 1000 ) );
            Assert.Equal( "Fix to save · Problem (and 1000 more)", text.Editor.FixToSave( "Problem", 1000 ) );
            Assert.Equal( "Profile 1000", SavedNames.Profile( 1000 ) );
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [AvaloniaFact]
    public async Task GermanSettingsEditsWriteInvariantStoredNumbers( )
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "de-DE" );
            await SettingsWindowTests.With( async ( window, document, paths ) =>
            {
                var font = AboutWindowTests.Find<TextBox>( window, "overlay_statusBarFontSize" );
                SettingsWindowTests.Type( font, "17.25" );
                Assert.Equal( 17.25f, document.Config.Overlay.StatusBarFontSize );
                EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
                AboutWindowTests.Find<Slider>( window, "toolbar_positionX" ).Value = 25;
                Assert.True( await document.SaveAsync( ) );
                using var json = System.Text.Json.JsonDocument.Parse( await File.ReadAllTextAsync( paths.Config ) );
                var overlay = json.RootElement.GetProperty( "overlay" );
                var toolbar = json.RootElement.GetProperty( "toolbar" );
                Assert.Equal( "17.25", overlay.GetProperty( "statusBarFontSize" ).GetRawText( ) );
                Assert.Equal( "0.25", toolbar.GetProperty( "positionX" ).GetRawText( ) );
            }, section: ConfiguratorSections.Overlay );
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static void AssertSelected( IEnumerable<string> values, AppPaths paths, AppConfig config )
    {
        var names = config.Boards.Templates.Select( template => template.Name )
            .Concat( config.Boards.Templates.Select( template => template.Id ) )
            .Concat( BoardsConfig.Shipped.Select( board => board.Id ) )
            .Concat( config.RenderProfiles.Profiles.Select( profile => profile.Name ) )
            .Append( "⋯" )
            .Append( BuildInfo.ProductName )
            .Append( paths.Config )
            .ToHashSet( StringComparer.Ordinal );

        Assert.All( values.Where( value => !names.Contains( value ) && ColorText.Parse( value ) is null && !int.TryParse( value, out _ ) ), Selected );
    }

    private static void Selected( string? value ) => Assert.StartsWith( "[!! ", value, StringComparison.Ordinal );

    private static IEnumerable<string> Labels( Control root ) => root
        .GetSelfAndVisualDescendants( )
        .OfType<Control>( )
        .Where( control => control.IsEffectivelyVisible )
        .SelectMany( TextOf )
        .Where( value => !string.IsNullOrWhiteSpace( value ) )
        .Cast<string>( );

    private static IEnumerable<string?> TextOf( Control control ) =>
    [
        control is TextBlock block ? block.Text : null,
        control is ContentControl { Content: string text } ? text : null,
        control is TextBox box ? box.PlaceholderText : null,
        ToolTip.GetTip( control ) as string,
        AutomationProperties.GetName( control ),
        AutomationProperties.GetHelpText( control )
    ];

    private static void Click( Window window, string name ) => AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, name ) );
}
