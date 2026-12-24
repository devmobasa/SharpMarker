using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class SettingsMetadataTests
{
    [Fact]
    public void CaptionTablesHoldOnlyWhatHasNoLabel( )
    {
        AssertCaptionKeys( new EnglishSettingsText( ) );
        AssertCaptionKeys( new SimplifiedChineseSettingsText( ) );
    }

    [Fact]
    public void SectionAndSettingTablesCoverTheSchemaWithoutStaleIdentities( )
    {
        var data = JsonSerializer.SerializeToNode( new AppConfig( ), ConfigJson.Default.AppConfig )!.AsObject( );
        var text = ConfiguratorText.English.Settings;

        var sections = SettingsSections.Available( )
            .SelectMany( SettingsSections.OnPage )
            .Where( section => section != "ui" );
        Assert.Equal( sections.Order( StringComparer.Ordinal ), text.SectionEntries.Keys.Order( StringComparer.Ordinal ) );
        Assert.All( text.SettingEntries.Keys, path => Assert.True( HasSetting( data, path ), "Stale setting metadata: " + path ) );
    }

    [Fact]
    public void SelectedTablesTranslateLabelsDescriptionsAndUnitsAndKeepIdsAndUserNames( )
    {
        var english = ConfiguratorText.English.Settings;
        var pseudo = new EnglishSettingsText( static value => "[!! " + value + " !!]" );
        Assert.Equal( english.CaptionEntries.Keys, pseudo.CaptionEntries.Keys );
        Assert.Equal( english.SectionEntries.Keys, pseudo.SectionEntries.Keys );
        Assert.Equal( english.SettingEntries.Keys, pseudo.SettingEntries.Keys );
        Assert.Equal( "[!! Starting stroke width, within the limits below. !!]", pseudo.Setting( "drawing", "defaultThickness" ).Description );
        Assert.Equal( "[!! px !!]", pseudo.Setting( "drawing", "defaultThickness" ).Unit );
        Assert.Equal( "[!! The board's name. !!]",
            pseudo.Setting( "overlay", "showStatusBoard" ).Description );
        Assert.Equal( "[!! Font size !!]", pseudo.Setting( "overlay", "helpFontSize" ).Label );
        Assert.Equal( "[!! Colour profiles !!]", pseudo.Title( "renderProfiles" ) );
        Assert.Equal( "Custom extension", pseudo.Caption( "Custom extension" ) );
    }

    private static void AssertCaptionKeys( SettingsText text )
    {
        // The window shows the captions of the drag tools' mouse buttons and of the switch that the toolbar's layout rows need directly.
        string[] direct = ["left", "middle", "right", "enabled"];
        var data = JsonSerializer.SerializeToNode( new AppConfig( ), ConfigJson.Default.AppConfig )!.AsObject( );
        var expected = UnlabelledSettingKeys( data, text )
            .Concat( SectionsTitledByCaption( text ) )
            .Concat( direct )
            .ToHashSet( StringComparer.Ordinal );

        var missing = expected.Except( text.CaptionEntries.Keys );
        var unused = text.CaptionEntries.Keys.Except( expected );

        Assert.Equal( "", string.Join( ", ", missing.Order( StringComparer.Ordinal ) ) );
        Assert.Equal( "", string.Join( ", ", unused.Order( StringComparer.Ordinal ) ) );
    }

    /// <summary>
    /// The settings without a label in their own entry: the rows, and the keys without a row, such as the board templates, which the notice
    /// about unused values can name.
    /// </summary>
    private static IEnumerable<string> UnlabelledSettingKeys( JsonObject data, SettingsText text )
    {
        foreach ( var (section, value) in data )
        {
            if ( value is not JsonObject settings )
            {
                continue;
            }

            foreach ( var (key, _) in settings.Where( setting => text.Setting( section, setting.Key ).Label is null ) )
            {
                yield return key;
            }
        }
    }

    /// <summary>The sections and pages without a title of their own.</summary>
    private static IEnumerable<string> SectionsTitledByCaption( SettingsText text ) => text.SectionEntries.Keys
        .Except( EnglishSettingsText.SectionTitles.Keys )
        .Except( new EnglishTouchSettingsText( ).Sections.Keys );

    private static bool HasSetting( JsonObject data, string path )
    {
        var parts = path.Split( '.' );

        return parts.Length == 2 && data[parts[0]] is JsonObject section && section.ContainsKey( parts[1] );
    }
}
