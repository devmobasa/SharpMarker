using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>A page transition's snapshots: one that could not be taken is taken again, never drawn as missing.</summary>
public sealed class PageTransitionPainterTests
{
    /// <summary>
    /// A snapshot can throw while it is taken, as when its pixels cannot be allocated; here a borrowed image throws once. The next frame
    /// takes the snapshot again instead of finding the transition prepared and drawing a snapshot that does not exist.
    /// </summary>
    [Fact]
    public void ASnapshotThatThrowsIsTakenAgainByTheNextFrame( )
    {
        var failing = true;

        SKImage? Borrowed( AssetId asset )
        {
            if ( failing )
            {
                throw new InvalidOperationException( "snapshot proof" );
            }

            return null;
        }

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new PageTransitionPainter( text, Borrowed );
        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        var transition = Transition( );

        Assert.Throws<InvalidOperationException>( ( ) => painter.Prepare( transition, 1, InkColors.AsDrawn, true ) );
        failing = false;
        painter.Prepare( transition, 1, InkColors.AsDrawn, true );
        painter.Paint( canvas, new( 0, 0, 400, 300 ), transition );

        Assert.Equal( new SKColor( 250, 250, 250 ), target.GetPixel( 100, 150 ) );
    }

    /// <summary>
    /// A page opened from its card in Boards and pages grows from the card over the page left. Between two pages with paper of their own,
    /// no frame of it lets the desktop show through.
    /// </summary>
    [Theory]
    [InlineData( 0.05f )]
    [InlineData( 0.5f )]
    [InlineData( 0.95f )]
    public void ACardOpeningBetweenPapersStaysOpaque( float progress )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new PageTransitionPainter( text, _ => null );
        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        var transition = CardOpening( Paper( ), progress );

        painter.Prepare( transition, 1, InkColors.AsDrawn, true );
        painter.Paint( canvas, new( 0, 0, 400, 300 ), transition );

        Assert.All( Corners( target ), pixel => Assert.Equal( byte.MaxValue, pixel.Alpha ) );
    }

    /// <summary>Toward the live desktop the page left still fades, so the desktop comes back as its paper goes.</summary>
    [Fact]
    public void ACardOpeningToTheLiveDesktopFadesThePageLeft( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new PageTransitionPainter( text, _ => null );
        using var target = ComposerTests.Target( );
        using var canvas = new SKCanvas( target );
        var transition = CardOpening( Backdrop.Live, 0.5f );

        painter.Prepare( transition, 1, InkColors.AsDrawn, true );
        painter.Paint( canvas, new( 0, 0, 400, 300 ), transition );

        Assert.All( Corners( target ), pixel => Assert.InRange( pixel.Alpha, 1, byte.MaxValue - 1 ) );
    }

    /// <summary>A light page opening, from a card in the middle of the screen, into a page with the given backdrop.</summary>
    private static PageTransitionVisual CardOpening( Backdrop after, float progress )
    {
        var page = Session.Create( ).Document.Active;
        var view = new Viewport( new( 400, 300 ) );

        return new PageTransitionVisual( page, Paper( ), view, page, after, view, progress, 1, false ) { Card = new( 150, 120, 250, 180 ) };
    }

    private static Backdrop Paper( ) => Backdrop.Of( BoardLook.Solid( new( 250, 250, 250 ) ), new InheritBackground( ) );

    /// <summary>Pixels near each corner, outside the card at every stage but the last.</summary>
    private static SKColor[] Corners( SKBitmap target ) =>
        [target.GetPixel( 5, 5 ), target.GetPixel( 394, 5 ), target.GetPixel( 5, 294 ), target.GetPixel( 394, 294 )];

    /// <summary>A page with an image, whose pixels the painter borrows, sliding to the same page over a light board.</summary>
    private static PageTransitionVisual Transition( )
    {
        var box = ComposerTests.Box( 300, 200 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = box.Style,
            Asset = new( new string( 'a', 64 ) ),
            Size = new( 20, 20 )
        };

        var page = Session.Create( ).Document.Active with { Shapes = [image] };
        var backdrop = Backdrop.Of( BoardLook.Solid( new( 250, 250, 250 ) ), new InheritBackground( ) );
        var view = new Viewport( new( 400, 300 ) );

        return new( page, backdrop, view, page, backdrop, view, 0.4f, 1, false );
    }
}
