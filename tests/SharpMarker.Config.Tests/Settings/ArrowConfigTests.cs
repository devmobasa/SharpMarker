using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class ArrowConfigTests
{
    [Theory]
    [InlineData( -1, 1, 15 )]
    [InlineData( 15, 15, 15 )]
    [InlineData( 60, 60, 60 )]
    [InlineData( 999, 500, 60 )]
    [InlineData( float.NaN, 32, 28 )]
    [InlineData( float.PositiveInfinity, 32, 28 )]
    [InlineData( float.NegativeInfinity, 32, 28 )]
    public void GeometryIsFiniteAndClampedWithoutChangingOtherDrawingDefaults( float input, float length, float angle )
    {
        var drawing = new DrawingConfig { ArrowHeadLength = input, ArrowHeadAngle = input, DefaultThickness = 17 }.Normalize( );

        Assert.Equal( length, drawing.ArrowHeadLength );
        Assert.Equal( angle, drawing.ArrowHeadAngle );
        Assert.Equal( 17, drawing.DefaultThickness );
    }

    [Fact]
    public void UnknownChoicesNormalizeToStandardAndEnd( )
    {
        var drawing = new DrawingConfig { ArrowStyle = ( DefaultArrowStyle ) 99, ArrowHeads = ( DefaultArrowHeads ) 99 }.Normalize( );

        Assert.Equal( DefaultArrowStyle.Standard, drawing.ArrowStyle );
        Assert.Equal( DefaultArrowHeads.End, drawing.ArrowHeads );
    }

    [Theory]
    [InlineData( "Standard", "End" )]
    [InlineData( "Pointy", "Start" )]
    [InlineData( "Curved", "Both" )]
    public void AuthoredArrowDefaultsRoundTripThroughTheStore( string style, string heads )
    {
        var root = Directory.CreateTempSubdirectory( "sm-arrow-config-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, $$$"""
                {"drawing":{"arrowHeadLength":47.5,"arrowHeadAngle":39.5,"arrowStyle":"{{{style}}}","arrowHeads":"{{{heads}}}"}}
                """ );

            var loaded = store.Load( );
            Assert.Empty( loaded.Issues );
            Assert.True( store.Save( loaded.Config ).Success );

            var saved = JsonNode.Parse( File.ReadAllText( paths.Config ) )!["drawing"]!;
            Assert.Equal( 47.5f, saved["arrowHeadLength"]!.GetValue<float>( ) );
            Assert.Equal( 39.5f, saved["arrowHeadAngle"]!.GetValue<float>( ) );
            Assert.Equal( style, saved["arrowStyle"]!.GetValue<string>( ) );
            Assert.Equal( heads, saved["arrowHeads"]!.GetValue<string>( ) );
            Assert.Equal( ConfigurationStore.Format( loaded.Config ), ConfigurationStore.Format( store.Load( ).Config ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void InvalidArrowLeavesFallBackIndependently( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-arrow-invalid-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, """
                {"drawing":{"arrowHeadLength":"long","arrowHeadAngle":72,"arrowStyle":"double","arrowHeads":"Both","defaultThickness":17}}
                """ );

            var loaded = new ConfigurationStore( paths ).Load( );
            Assert.Equal( 32, loaded.Config.Drawing.ArrowHeadLength );
            Assert.Equal( 60, loaded.Config.Drawing.ArrowHeadAngle );
            Assert.Equal( DefaultArrowStyle.Standard, loaded.Config.Drawing.ArrowStyle );
            Assert.Equal( DefaultArrowHeads.Both, loaded.Config.Drawing.ArrowHeads );
            Assert.Equal( 17, loaded.Config.Drawing.DefaultThickness );
            Assert.Contains( loaded.Issues, issue => issue.Key == "drawing.arrowHeadLength" );
            Assert.Contains( loaded.Issues, issue => issue.Key == "drawing.arrowStyle" );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
