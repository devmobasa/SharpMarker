using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class SettingsMetadataTests
{
    [Fact]
    public void CaptionAndSectionTablesCoverTheSchemaWithoutStaleIdentities( )
    {
        var data = JsonSerializer.SerializeToNode( new AppConfig( ), ConfigJson.Default.AppConfig )!.AsObject( );
        var keys = new HashSet<string>( StringComparer.Ordinal ) { "left", "middle", "right", "presets", "background" };
        CollectKeys( data, keys );
        var text = ConfiguratorText.English.Settings;
        Assert.Equal( keys.Order( StringComparer.Ordinal ), text.CaptionEntries.Keys.Order( StringComparer.Ordinal ) );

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

    private static bool HasSetting( JsonObject data, string path )
    {
        var parts = path.Split( '.' );

        return parts.Length == 2 && data[parts[0]] is JsonObject section && section.ContainsKey( parts[1] );
    }

    private static void CollectKeys( JsonNode node, HashSet<string> keys )
    {
        if ( node is JsonObject value )
        {
            foreach ( var pair in value )
            {
                keys.Add( pair.Key );
                if ( pair.Value is { } child )
                {
                    CollectKeys( child, keys );
                }
            }
        }
        else if ( node is JsonArray array )
        {
            foreach ( var child in array.OfType<JsonNode>( ) )
            {
                CollectKeys( child, keys );
            }
        }
    }
}
