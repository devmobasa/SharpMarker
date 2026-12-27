using SkiaSharp;
using Wayscriber.Domain;

namespace Wayscriber.Rendering.Tests;

/// <summary>The selection frame with an outline around each selected object, and nothing around what lies between them.</summary>
public sealed class SelectionOutlinePaintingTests
{
    [Fact]
    public void EachObjectIsOutlinedAndTheSpaceBetweenThemIsLeftAlone( )
    {
        using var plain = Render( [] );
        using var outlined = Render( [Outline( 100, 160 ), Outline( 240, 300 )] );

        Assert.NotEqual( plain.GetPixel( 160, 150 ), outlined.GetPixel( 160, 150 ) );
        Assert.NotEqual( plain.GetPixel( 240, 150 ), outlined.GetPixel( 240, 150 ) );
        Assert.Equal( plain.GetPixel( 200, 150 ), outlined.GetPixel( 200, 150 ) );
        Assert.Equal( plain.GetPixel( 130, 150 ), outlined.GetPixel( 130, 150 ) );
    }

    [Fact]
    public void TheSharedFrameIsSolidAloneAndDashedWithObjectOutlines( )
    {
        using var empty = RenderEmpty( );
        using var solid = Render( [] );
        using var dashed = Render( [Outline( 100, 160 ), Outline( 240, 300 )] );

        var solidPainted = 0;
        var dashedPainted = 0;
        var dashedGaps = 0;
        for ( var x = 105; x < 295; x++ )
        {
            var background = empty.GetPixel( x, 80 );
            if ( solid.GetPixel( x, 80 ) != background )
            {
                solidPainted++;
            }

            if ( dashed.GetPixel( x, 80 ) != background )
            {
                dashedPainted++;
            }
            else
            {
                dashedGaps++;
            }
        }

        Assert.Equal( 190, solidPainted );
        Assert.True( dashedPainted > 0 );
        Assert.True( dashedGaps > 0 );
    }

    private static SelectionOutline Outline( float left, float right ) => new( new( left, 80 ), new( right, 80 ), new( right, 220 ), new( left, 220 ) );

    private static SKBitmap RenderEmpty( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var target = ComposerTests.Target( );
        composer.Render( target, ComposerTests.Frame( [] ), new( new( 400, 300 ) ) );

        return target;
    }

    private static SKBitmap Render( SelectionOutline[] objects )
    {
        var visual = new SelectionFrameVisual( new( 100, 80 ), new( 300, 80 ), new( 300, 220 ), new( 100, 220 ), null ) { Objects = [.. objects] };
        var frame = ComposerTests
            .Frame( [] )
            .Add( new( new( NodeLayer.Live, "selection-frame", 0 ), new( 98, 78, 302, 222 ), NodeSpace.Screen, visual ) );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var target = ComposerTests.Target( );
        composer.Render( target, frame, new( new( 400, 300 ) ) );

        return target;
    }
}
