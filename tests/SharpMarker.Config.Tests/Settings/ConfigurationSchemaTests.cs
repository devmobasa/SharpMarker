using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed partial class ConfigurationSchemaTests( ITestOutputHelper output )
{
    [Fact]
    public void PublishedSchemaMatchesTheConfigurationSerializationContract( )
    {
        var expected = File.ReadAllText( PublishedPath( ) ).ReplaceLineEndings( "\n" );
        var generated = ConfigurationSchema.Format( );
        if ( generated != expected )
        {
            output.WriteLine( "docs/config.schema.json is out of date. To write it again, run this command in the repository root." );
            output.WriteLine( "dotnet run --file tools/ExportConfigSchema.cs > docs/config.schema.json" );
        }

        Assert.Equal( generated, expected );
    }

    [Fact]
    public void TheSchemaAllowsPartialConfigAndDescribesBothSectionsAndBindings( )
    {
        var schema = JsonNode.Parse( ConfigurationSchema.Format( ) );
        var properties = schema!["properties"]!;

        Assert.False( schema["additionalProperties"]!.GetValue<bool>( ) );
        Assert.Null( schema["required"] );
        Assert.Equal( "boolean", properties["daemon"]!["properties"]!["enabled"]!["type"]!.GetValue<string>( ) );
        Assert.Equal( "array", properties["keybindings"]!["additionalProperties"]!["type"]!.GetValue<string>( ) );
    }

    [Fact]
    public void TheOptionalSchemaVersionOnlyAllowsVersionOne( )
    {
        var schema = JsonNode.Parse( ConfigurationSchema.Format( ) );
        var version = schema!["properties"]!["schemaVersion"]!;

        Assert.Null( schema["required"] );
        Assert.Equal( "integer", version["type"]!.GetValue<string>( ) );
        Assert.Equal( 1, version["const"]?.GetValue<int>( ) );
    }

    [Fact]
    public void StrokeControlsOnlyAllowsTheStringsAcceptedByItsConverter( )
    {
        var schema = JsonNode.Parse( ConfigurationSchema.Format( ) );
        var strokeControls = Assert.IsType<JsonObject>( schema!["properties"]!["toolbar"]!["properties"]!["strokeControls"] );
        var tokens = strokeControls["enum"]!.AsArray( );

        Assert.Equal( "string", strokeControls["type"]!.GetValue<string>( ) );
        Assert.Equal( ["panel", "meter", "meters", "stepper", "steppers"], tokens.Select( token => token!.GetValue<string>( ) ) );
    }

    [Theory]
    [InlineData( "drawing", "defaultThickness", 0.5, 96.0 )]
    [InlineData( "drawing", "minThickness", 0.5, 12.0 )]
    [InlineData( "drawing", "eraserSize", 0.0, 96.0 )]
    [InlineData( "overlay", "paletteNoticeMs", 0.0, 5000.0 )]
    [InlineData( "session", "maxPersistedUndoDepth", 10.0, 1000.0 )]
    [InlineData( "session", "maxShapesPerPage", 1.0, null )]
    [InlineData( "overlay", "helpFontSize", null, null )]
    public void NumbersNameTheRangeALoadKeepsThemTo( string section, string key, double? minimum, double? maximum )
    {
        var schema = JsonNode.Parse( ConfigurationSchema.Format( ) );
        var setting = schema!["properties"]![section]!["properties"]![key]!;

        Assert.Equal( minimum, setting["minimum"]?.GetValue<double>( ) );
        Assert.Equal( maximum, setting["maximum"]?.GetValue<double>( ) );
    }

    [Fact]
    public void ATemplateNamesTheSpacingItMayHave( )
    {
        var schema = JsonNode.Parse( ConfigurationSchema.Format( ) );
        var spacing = schema!["properties"]!["boards"]!["properties"]!["templates"]!["items"]!["properties"]!["spacing"]!;

        Assert.Equal( 8, spacing["minimum"]!.GetValue<int>( ) );
        Assert.Equal( 200, spacing["maximum"]!.GetValue<int>( ) );
    }

    [Fact]
    public void TheSettingsReferenceNamesEveryKey( )
    {
        var schema = JsonNode.Parse( ConfigurationSchema.Format( ) );
        var code = string.Join( '\n', CodePattern( ).Matches( File.ReadAllText( ReferencePath( ) ) ).Select( match => match.Value ) );

        var missing = Keys( schema!, "" )
            .Where( path => !Regex.IsMatch( code, $@"(?<![\w$]){Regex.Escape( path[(path.LastIndexOf( '.' ) + 1)..] )}(?!\w)" ) )
            .ToArray( );

        Assert.True( missing.Length == 0, string.Join( '\n', missing ) );
    }

    /// <summary>The path of each key under a schema, also of the keys of list entries.</summary>
    private static IEnumerable<string> Keys( JsonNode schema, string prefix )
    {
        var nested = schema["items"] is JsonObject items ? Keys( items, prefix ) : [];
        if ( schema["properties"] is not JsonObject properties )
        {
            return nested;
        }

        return properties.SelectMany( property => Keys( property.Value!, $"{prefix}{property.Key}." ).Prepend( prefix + property.Key ) );
    }

    /// <summary>Fenced blocks and code spans, which is where the reference names keys.</summary>
    [GeneratedRegex( "```.*?```|`[^`\n]+`", RegexOptions.Singleline )]
    private static partial Regex CodePattern( );

    private static string PublishedPath( ) => DocumentPath( "config.schema.json" );

    private static string ReferencePath( ) => DocumentPath( "configuration.md" );

    private static string DocumentPath( string name, [CallerFilePath] string source = "" ) =>
        Path.GetFullPath( Path.Combine( Path.GetDirectoryName( source )!, "../../../docs", name ) );
}
