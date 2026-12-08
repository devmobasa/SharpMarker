using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class ConfigurationSchemaTests
{
    [Fact]
    public void PublishedSchemaMatchesTheConfigurationSerializationContract( )
    {
        var expected = File.ReadAllText( PublishedPath( ) ).ReplaceLineEndings( "\n" );
        var generated = ConfigurationSchema.Format( );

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

    private static string PublishedPath( [CallerFilePath] string source = "" ) =>
        Path.GetFullPath( Path.Combine( Path.GetDirectoryName( source )!, "../../../docs/config.schema.json" ) );
}
