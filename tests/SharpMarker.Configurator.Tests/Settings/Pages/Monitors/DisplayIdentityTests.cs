using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class DisplayIdentityTests
{
    [AvaloniaFact]
    public async Task SectionNavigationAndEditsSurviveDifferentCaptions( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var drawing = EditorTests.Sections( window ).Items.OfType<ListBoxItem>( ).Single( item => Equals( item.Tag, "drawing" ) );
            drawing.Content = "Toolbar";
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) ).Value = 17;

            Assert.Same( drawing, EditorTests.Sections( window ).SelectedItem );
            Assert.Equal( 17, document.Config.Drawing.DefaultThickness );
            Assert.Equal( "Drawing", AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task FilterControlsKeepTheirNamesWhenTheirCaptionsChange( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            var filter = AboutWindowTests.Find<Avalonia.Controls.Primitives.ToggleButton>( window, KeybindingNames.Filter( KeybindingFilter.Unbound ) );
            filter.Content = "All";
            AboutWindowTests.Click( filter );
            await AboutWindowTests.Settle( );

            Assert.True( filter.IsChecked );
            Assert.Equal( "filter_unbound", filter.Name );
            Assert.False( document.Dirty );
        } );
    }

    [AvaloniaFact]
    public async Task SidebarGroupsExposeStableNames( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var headings = EditorTests.Sections( window ).Items.OfType<ListBoxItem>( ).Where( item => item.Tag is null ).ToArray( );

            Assert.Equal( ["group_overlay", "group_drawing", "group_output", "group_shortcuts", "group_system"], headings.Select( item => item.Name ) );
            await Task.CompletedTask;
        } );
    }

    [Theory]
    [InlineData( "defaultThickness", "Default thickness" )]
    [InlineData( "fontSize", "Font size" )]
    [InlineData( "updateFeedUrl", "Update feed URL" )]
    [InlineData( "inputHud", "Input HUD" )]
    [InlineData( "showStatusHelp", "Show status help" )]
    public void KnownJsonKeysHaveExplicitEnglishCaptions( string key, string caption ) =>
        Assert.Equal( caption, SettingsCatalog.Caption( key, ConfiguratorText.English ) );

    [Fact]
    public void UnknownNamesStayVerbatimAndAreNeverInterpretedAsEnglish( )
    {
        Assert.Equal( "MyCustomValue", SettingsCatalog.Caption( "MyCustomValue", text: ConfiguratorText.English ) );
        Assert.Equal( "MyCustomValue", ChoiceCaptions.Caption( "extension", "MyCustomValue", text: ConfiguratorText.English.Choices ) );
    }

    [Fact]
    public void EverySettingsKeyAndEnumChoiceHasItsExpectedEnglishCaption( )
    {
        var settings = SettingsDefaults.Serialize( new AppConfig( ) );
        foreach ( var section in ConfigJson.Default.AppConfig.Properties )
        {
            // Touch introduced explicit captions and wire tokens; its bilingual golden owns them, rather than the former naming convention.
            if ( section.Name == TouchNames.Section )
            {
                continue;
            }

            var metadata = ConfigJson.Default.GetTypeInfo( section.PropertyType );
            if ( metadata?.Kind != JsonTypeInfoKind.Object || settings[section.Name] is not JsonObject fields )
            {
                continue;
            }

            Assert.Equal( FormerKeyCaption( section.Name ), SettingsCatalog.Caption( section.Name, text: ConfiguratorText.English ) );
            foreach ( var property in metadata.Properties )
            {
                if ( !fields.ContainsKey( property.Name ) )
                {
                    continue;
                }

                Assert.Equal( ExpectedKeyCaption( property.Name ), SettingsCatalog.Caption( property.Name, text: ConfiguratorText.English ) );
                AssertFormerEnumCaptions( property );
            }
        }
    }

    private static void AssertFormerEnumCaptions( JsonPropertyInfo property )
    {
        // Message choices have explicit wire tokens and captions, pinned by MessageSettingsGoldenTests.
        if ( property.PropertyType == typeof( DecisionPosition ) || property.PropertyType == typeof( DecisionLater ) )
        {
            return;
        }

        if ( !property.PropertyType.IsEnum )
        {
            return;
        }

        foreach ( var value in Enum.GetNames( property.PropertyType ) )
        {
            Assert.Equal( FormerChoiceCaption( value ), ChoiceCaptions.Caption( property.Name, value, text: ConfiguratorText.English.Choices ) );
        }
    }

    private static string ExpectedKeyCaption( string key ) => key switch
    {
        "multiMonitor" => "Allow switching monitors",
        "useSeveralMonitors" => "Draw across selected monitors",
        "pagePerMonitor" => "Choose pages separately on each monitor",
        "shapeDragModifierKeys" => "Ctrl/Shift style keys",
        "noticeMs" => "Info lifetime",
        "toastMs" => "Result lifetime",
        "toastPauseOnHover" => "Pause results on hover",
        "decisionPosition" => "Decision position",
        "decisionLater" => "Later hides decisions",
        "floatingBadgeAlways" => "Always show floating badge",
        "showActiveOutputAlways" => "Always show active output",
        "showQuestionMarkNumbers" => "Show mark numbers on screen questions",
        _ => FormerKeyCaption( key )
    };

    // Unchanged captions retain the previous English convention independently of the explicit tables: the key's words in sentence case,
    // spelled as the interface spells them.
    private static string FormerKeyCaption( string key )
    {
        if ( key == "tablet" )
        {
            return "Tablet and touch";
        }

        var words = KeyWords( key ).Select( word => WordSpellings.GetValueOrDefault( word, word ) );
        var caption = string.Join( ' ', words );

        return char.ToUpperInvariant( caption[0] ) + caption[1..];
    }

    /// <summary>The lowercase words of a camel-case key or choice, such as "default" and "color" for "defaultColor".</summary>
    private static string[] KeyWords( string key )
    {
        var spaced = key.Select( ( letter, index ) => index > 0 && char.IsUpper( letter ) ? " " + letter : letter.ToString( ) );

        return string.Concat( spaced )
            .ToLowerInvariant( )
            .Split( ' ' );
    }

    /// <summary>Key words the interface spells differently: British spelling, acronyms in capitals and sizes in binary units.</summary>
    private static readonly IReadOnlyDictionary<string, string> WordSpellings = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["behavior"] = "behaviour",
        ["center"] = "centre",
        ["color"] = "colour",
        ["colors"] = "colours",
        ["dpi"] = "DPI",
        ["hud"] = "HUD",
        ["kb"] = "KiB",
        ["mb"] = "MiB",
        ["ocr"] = "OCR",
        ["pdf"] = "PDF",
        ["ui"] = "UI",
        ["url"] = "URL"
    };

    private static string FormerChoiceCaption( string value )
    {
        // A video height has no former caption, and an enum name cannot start with its digits.
        if ( value is ['P', .. var height] && height.All( char.IsDigit ) )
        {
            return height + "p";
        }

        if ( value.All( letter => char.IsUpper( letter ) || char.IsDigit( letter ) ) )
        {
            return value;
        }

        return FormerKeyCaption( value );
    }
}
