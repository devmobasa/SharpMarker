using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class SpotlightConfigurationTests
{
    [Theory]
    [InlineData( -2, 1 )]
    [InlineData( 1, 1 )]
    [InlineData( 2.25f, 2.25f )]
    [InlineData( 9, 4 )]
    [InlineData( float.NaN, 1 )]
    [InlineData( float.PositiveInfinity, 1 )]
    public void MagnificationClampsAndNonfiniteValuesUseTheDefault( float value, float expected )
    {
        var config = new PresentationConfig { SpotlightMagnification = value }.Normalize( );

        Assert.Equal( expected, config.SpotlightMagnification );
    }

    [Theory]
    [InlineData( 1, -1, 1 )]
    [InlineData( 1, 1, 1.25f )]
    [InlineData( 2.25f, -1, 2 )]
    [InlineData( 3.75f, 1, 4 )]
    [InlineData( 4, 1, 4 )]
    public void StepsAreQuarterTurnsWithinOneToFour( float value, float steps, float expected ) =>
        Assert.Equal( expected, SpotlightValues.StepMagnification( value, steps ) );

    [Theory]
    [InlineData( -1, -1, 0.1f, 0 )]
    [InlineData( 2, 2, 0.95f, 0.9f )]
    [InlineData( float.NaN, float.NaN, 160 / 255f, 0 )]
    public void DimAndFeatherKeepTheirRangesAndTheExistingLook( float dim, float feather, float expectedDim, float expectedFeather )
    {
        var config = new PresentationConfig { SpotlightDimOpacity = dim, SpotlightFeather = feather }.Normalize( );

        Assert.Equal( expectedDim, config.SpotlightDimOpacity );
        Assert.Equal( expectedFeather, config.SpotlightFeather );
    }

    [Fact]
    public void PresentationValuesRoundTripThroughTheSettingsFile( )
    {
        var root = Directory.CreateTempSubdirectory( "spotlight-settings-" );
        try
        {
            var store = new ConfigurationStore( new( root.FullName, root.FullName, root.FullName, root.FullName ) );
            Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
            File.WriteAllText( store.WritePath,
                """{"overlay":{"spotlightMagnification":2.25,"spotlightDimOpacity":0.8,"spotlightFeather":0.35}}""" );
            var loaded = store.Load( );
            Assert.Empty( loaded.Issues );
            var json = JsonNode.Parse( ConfigurationStore.Format( loaded.Config ) )!["overlay"]!;
            Assert.Equal( 2.25f, json["spotlightMagnification"]!.GetValue<float>( ) );
            Assert.Equal( 0.8f, json["spotlightDimOpacity"]!.GetValue<float>( ) );
            Assert.Equal( 0.35f, json["spotlightFeather"]!.GetValue<float>( ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
