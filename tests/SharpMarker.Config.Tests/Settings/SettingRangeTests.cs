using System.Globalization;
using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class SettingRangeTests
{
    [Theory]
    [InlineData( "drawing", "defaultThickness", "0.5", "96" )]
    [InlineData( "drawing", "minThickness", "0.5", "12" )]
    [InlineData( "drawing", "eraserSize", "0", "96" )]
    [InlineData( "session", "maxPersistedUndoDepth", "10", "1000" )]
    [InlineData( "session", "maxShapesPerPage", "1", null )]
    [InlineData( "overlay", "helpFontSize", null, null )]
    public void ANumberHasTheRangeALoadKeepsItTo( string section, string key, string? minimum, string? maximum )
    {
        var range = SettingRange.Of( section, key );

        Assert.Equal( new SettingRange( Bound( minimum ), Bound( maximum ) ), range );
    }

    [Fact]
    public void ASettingThatIsNoNumberHasNoRange( )
    {
        Assert.Null( SettingRange.Of( "drawing", "fontFamily" ) );
    }

    [Fact]
    public void EveryNumberOfTheSchemaHasARange( )
    {
        var sections = JsonNode.Parse( ConfigurationSchema.Format( ) )!["properties"]!.AsObject( );

        var numbers = sections
            .Where( section => section.Value!["properties"] is JsonObject )
            .SelectMany( section => section.Value!["properties"]!.AsObject( ).Select( setting => (Section: section.Key, setting.Key, Schema: setting.Value!) ) )
            .Where( setting => IsNumber( setting.Schema ) )
            .ToArray( );

        Assert.Equal( 74, numbers.Length );
        Assert.All( numbers, number => Assert.NotNull( SettingRange.Of( number.Section, number.Key ) ) );
    }

    private static decimal? Bound( string? bound ) => bound is null ? null : decimal.Parse( bound, CultureInfo.InvariantCulture );

    /// <summary>Whether the setting's type is a number, also when it may be null.</summary>
    private static bool IsNumber( JsonNode setting )
    {
        var types = setting["type"] switch
        {
            JsonArray several => several.Select( type => type!.GetValue<string>( ) ),
            JsonValue one => [one.GetValue<string>( )],
            _ => []
        };

        return types.Any( type => type is "integer" or "number" );
    }
}
