using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Previews;

namespace SharpMarker.Services.Tests;

public sealed class StylePreviewTests
{
    [Fact]
    public void SampleHasInkHighlightArrowAndTextAndUsesDraftDefaults( )
    {
        var config = new AppConfig
        {
            Drawing = new( )
            {
                ArrowHeadLength = 42,
                ArrowHeadAngle = 35,
                ArrowStyle = DefaultArrowStyle.Curved,
                ArrowHeads = DefaultArrowHeads.Both,
                FontItalic = true
            }
        };
        var scene = StylePreviewScene.Build( config, new EnglishStylePreviewText( ) );
        Assert.Equal( 5, scene.Shapes.Length );
        Assert.Contains( scene.Shapes, shape => shape is StrokeShape { Kind: StrokeKind.Pen } );
        Assert.Contains( scene.Shapes, shape => shape is StrokeShape { Kind: StrokeKind.Highlighter } );
        var arrow = Assert.Single( scene.Shapes.OfType<ArrowShape>( ) );
        Assert.Equal( 42, arrow.HeadLength );
        Assert.Equal( 35, arrow.HeadAngle );
        Assert.Equal( ArrowStyle.Curved, arrow.ArrowStyle );
        Assert.Equal( ArrowHeads.Both, arrow.Heads );
        Assert.Contains( scene.Shapes, shape => shape is TextShape { Text: "Label", TextStyle.Italic: true } );
    }

    [Fact]
    public void SmoothingChangesTheFinishedSampleGeometry( )
    {
        var config = new AppConfig { Drawing = new( ) { SmoothingPasses = 0 } };
        var text = new EnglishStylePreviewText( );
        var roughScene = StylePreviewScene.Build( config, text );
        var smoothScene = StylePreviewScene.Build( config with { Drawing = config.Drawing with { SmoothingPasses = 4 } }, text );

        var rough = roughScene.Shapes
            .OfType<StrokeShape>( )
            .First( );

        var smooth = smoothScene.Shapes
            .OfType<StrokeShape>( )
            .First( );

        Assert.NotEqual( rough.Points.ToArray( ), smooth.Points.ToArray( ) );
        Assert.Equal( rough.Points[0], smooth.Points[0] );
        Assert.Equal( rough.Points[^1], smooth.Points[^1] );
    }
}
