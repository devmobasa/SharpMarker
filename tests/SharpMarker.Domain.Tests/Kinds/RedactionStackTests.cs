using System.Collections.Immutable;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

/// <summary>The one rule for what a page's redactions hide: which shapes they cover, and what shows at a point below a shape.</summary>
public sealed class RedactionStackTests
{
    private const int Above = 10;

    private static readonly Point2 Inside = new( 50, 50 );

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    private static readonly Style Pen = new( new( 200, 30, 30 ), 10, null, 1, LineCap.Round, LineJoin.Round );

    [Theory]
    [InlineData( RedactionMode.Secure, true, true )]
    [InlineData( RedactionMode.BlackOut, true, true )]
    [InlineData( RedactionMode.Blur, false, true )]
    [InlineData( RedactionMode.Pixelate, false, true )]
    public void ALaterRedactionCoversWhatItTouches( RedactionMode mode, bool hidden, bool filtered )
    {
        var box = Box( 40, 40 );
        ImmutableArray<Shape> shapes = [box, Redaction( mode, 0, 0 )];
        var stack = RedactionStack.Of( shapes );

        Assert.Equal( hidden, stack.Covered( shapes, Kinds, Context ).Contains( box.Id ) );
        Assert.Equal( filtered, stack.Covered( shapes, Kinds, Context, filtered: true ).Contains( box.Id ) );
    }

    [Fact]
    public void AShapeDrawnOverARedactionIsNotCovered( )
    {
        ImmutableArray<Shape> shapes = [Redaction( RedactionMode.Secure, 0, 0 ), Box( 40, 40 )];

        Assert.Empty( RedactionStack.Of( shapes ).Covered( shapes, Kinds, Context ) );
    }

    /// <summary>A stroke paints half its width beyond its geometry, so a redaction that touches only that part covers it too.</summary>
    [Theory]
    [InlineData( 104, true )]
    [InlineData( 106, false )]
    public void TheWidthOfAStrokeCountsAsPartOfTheShape( float left, bool covered )
    {
        ImmutableArray<Shape> shapes = [Box( left, 40 ), Redaction( RedactionMode.Secure, 0, 0 )];

        Assert.Equal( covered, RedactionStack.Of( shapes ).Covered( shapes, Kinds, Context ).Count == 1 );
    }

    [Theory]
    [InlineData( RedactionMode.Secure, 28, 31, 38 )]
    [InlineData( RedactionMode.BlackOut, 0, 0, 0 )]
    public void APointBelowAShapeShowsTheFillOfTheRedactionThere( RedactionMode mode, int red, int green, int blue )
    {
        var stack = RedactionStack.Of( [Redaction( mode, 0, 0 )] );
        var fill = new Rgba( ( byte ) red, ( byte ) green, ( byte ) blue );

        Assert.Equal( new RedactionCover( true, fill ), stack.At( Inside, Above ) );
        Assert.Equal( default, stack.At( new( 150, 50 ), Above ) );
    }

    [Fact]
    public void TheTopmostRedactionBelowTheShapeDecides( )
    {
        var stack = RedactionStack.Of( [Redaction( RedactionMode.Secure, 0, 0 ), Redaction( RedactionMode.Blur, 0, 0 ), Box( 0, 0 )] );

        Assert.Equal( new RedactionCover( true, null ), stack.At( Inside, Above ) );
        Assert.Equal( new RedactionCover( true, RedactionKind.SecureFill ), stack.At( Inside, 1 ) );
    }

    /// <summary>What a later redaction hides may not be read for what is painted beside it; what a later blur covers shows, filtered.</summary>
    [Fact]
    public void ALaterRedactionHidesThePointOnlyWhenItHidesContent( )
    {
        var secured = RedactionStack.Of( [Box( 0, 0 ), Redaction( RedactionMode.Secure, 0, 0 )] );
        var blurred = RedactionStack.Of( [Box( 0, 0 ), Redaction( RedactionMode.Blur, 0, 0 )] );

        Assert.Equal( new RedactionCover( true, RedactionKind.SecureFill ), secured.At( Inside, 0 ) );
        Assert.Equal( default, blurred.At( Inside, 0 ) );
    }

    [Fact]
    public void AnEllipseLeavesItsCornersAndARotationTurnsTheArea( )
    {
        var ellipse = Redaction( RedactionMode.Secure, 0, 0 ) with { Area = new( RedactionAreaKind.Ellipse, new( 100, 100 ) ) };
        var turned = Redaction( RedactionMode.Secure, 0, 0 ) with
        {
            Placement = new( new( 0, 0 ), MathF.PI / 2 ),
            Area = new( RedactionAreaKind.Rectangle, new( 200, 20 ) )
        };

        Assert.False( RedactionStack.Of( [ellipse] ).At( new( 3, 3 ), Above ).Covered );
        Assert.True( RedactionStack.Of( [ellipse] ).At( Inside, Above ).Covered );
        Assert.True( RedactionStack.Of( [turned] ).At( new( 100, 90 ), Above ).Covered );
        Assert.False( RedactionStack.Of( [turned] ).At( new( 10, 10 ), Above ).Covered );
    }

    private static RectangleShape Box( float left, float top ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( left, top ), 0 ),
        Style = Pen,
        Size = new( 20, 20 )
    };

    private static RedactionShape Redaction( RedactionMode mode, float left, float top ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( left, top ), 0 ),
        Style = Pen,
        Area = new( RedactionAreaKind.Rectangle, new( 100, 100 ) ),
        Mode = mode
    };
}
