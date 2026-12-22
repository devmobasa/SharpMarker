using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// A replay under what its final drawing redacts, painted for random histories: shapes and redactions added, moved alone or together, reordered,
/// resized and deleted. A colour that belongs to one shape may show only where the final drawing's redactions leave that shape bare.
/// </summary>
public sealed class ReplayCoverTests
{
    private const int Width = 160;

    private const int Height = 120;

    private const int BytesPerPixel = 4;

    private const int Iterations = 150;

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    private static readonly Backdrop White = new( new( 255, 255, 255 ), null );

    /// <summary>One edit of the drawing: what it does, which shapes it takes, and where to.</summary>
    private readonly record struct Edit( int Operation, int First, int Second, int X, int Y );

    [Fact]
    public void NoFrameShowsMoreOfARedactedShapeThanTheFinalDrawing( ) => Gen
        .Select( Gen.Int[0, 8], Gen.Int[0, 50], Gen.Int[0, 50], Gen.Int[-60, 60], Gen.Int[-60, 60],
            ( operation, first, second, x, y ) => new Edit( operation, first, second, x, y ) )
        .Array[4, 14]
        .Sample( CheckFrames, iter: Iterations );

    /// <summary>The same history always gives the same drawing to compare with: a page without redactions keeps the very frames it had.</summary>
    [Fact]
    public void FramesOfAPageWithoutRedactionsStayAsTheyWere( )
    {
        ImmutableArray<Scene> frames = [Scene.Create( "Page" ) with { Shapes = [Box( 0, 10, 10 )] }];

        Assert.Equal( frames, ReplayFrames.Covered( frames, Kinds, Context ) );
    }

    private static void CheckFrames( Edit[] edits )
    {
        var history = History( edits );
        var final = history[^1];
        var covered = RedactionStack
            .Of( final.Shapes )
            .Covered( final.Shapes, Kinds, Context );

        var shown = ReplayFrames.Covered( history, Kinds, Context );
        var bare = Bare( final, covered );
        for ( var index = 0; index < shown.Length; index++ )
        {
            Assert.Distinct( shown[index].Shapes.Select( shape => shape.Id ) );
            AssertOnlyBare( shown[index], bare );
            if ( index + 1 < shown.Length )
            {
                AssertOnlyBare( ReplayFrames.Between( shown[index], shown[index + 1], 0.5f ), bare );
            }
        }
    }

    private static ImmutableArray<Scene> History( Edit[] edits )
    {
        var scene = Scene.Create( "Page" ) with { Shapes = [Box( 0, 20, 20 ), Line( 1, 60, 30 ), Redaction( 40, 20, RedactionMode.Secure )] };
        var frames = ImmutableArray.CreateBuilder<Scene>( );
        frames.Add( scene with { Shapes = [] } );
        frames.Add( scene with { Shapes = scene.Shapes[..2] } );
        frames.Add( scene );
        for ( var index = 0; index < edits.Length; index++ )
        {
            scene = scene with { Shapes = Apply( scene.Shapes, edits[index], index + 2 ) };
            frames.Add( scene );
        }

        return frames.ToImmutable( );
    }

    private static ImmutableArray<Shape> Apply( ImmutableArray<Shape> shapes, Edit edit, int number )
    {
        var left = Math.Abs( edit.X ) * 2;
        var top = Math.Abs( edit.Y );
        if ( edit.Operation == 0 || shapes.IsEmpty )
        {
            return shapes.Add( Box( number, left, top ) );
        }

        var first = edit.First % shapes.Length;
        var second = edit.Second % shapes.Length;

        return edit.Operation switch
        {
            1 => shapes.Add( Line( number, left, top ) ),
            2 => shapes.Add( Redaction( left, top, RedactionMode.Secure ) ),
            3 => shapes.Add( Redaction( left, top, RedactionMode.BlackOut ) ),
            4 => shapes.SetItem( first, Moved( shapes[first], edit ) ),
            5 or 6 => [.. shapes.Select( ( shape, place ) => place == first || place == second ? Moved( shape, edit ) : shape )],
            7 => shapes
                .RemoveAt( first )
                .Insert( second, shapes[first] ),
            _ => shapes.RemoveAt( first )
        };
    }

    private static Shape Moved( Shape shape, Edit edit )
    {
        var origin = shape.Placement.Origin;

        return shape with { Placement = shape.Placement with { Origin = new( origin.X + edit.X, origin.Y + edit.Y ) } };
    }

    /// <summary>Where each covered shape's colour shows with nothing else drawn than the redactions above it.</summary>
    private static Dictionary<int, HashSet<int>> Bare( Scene final, HashSet<ShapeId> covered )
    {
        var bare = new Dictionary<int, HashSet<int>>( );
        for ( var place = 0; place < final.Shapes.Length; place++ )
        {
            var shape = final.Shapes[place];
            if ( !covered.Contains( shape.Id ) )
            {
                continue;
            }

            var later = final
                .Shapes.Skip( place + 1 )
                .Where( RedactionKind.Hides );

            var color = Key( shape.Style.Stroke );
            var pixels = Pixels( final with { Shapes = [shape, .. later] } );
            bare[color] = [.. Enumerable.Range( 0, Width * Height ).Where( pixel => Key( pixels, pixel ) == color )];
        }

        return bare;
    }

    private static void AssertOnlyBare( Scene frame, Dictionary<int, HashSet<int>> bare )
    {
        var pixels = Pixels( frame );
        for ( var pixel = 0; pixel < Width * Height; pixel++ )
        {
            if ( bare.TryGetValue( Key( pixels, pixel ), out var allowed ) )
            {
                Assert.True( allowed.Contains( pixel ), $"A redacted shape shows at {pixel % Width}, {pixel / Width}" );
            }
        }
    }

    private static byte[] Pixels( Scene scene ) => DocumentRaster
        .RenderPixels( scene, White, new( new( Width, Height ) ), Width, Height, 1, _ => null, _ => null, antialiasing: false )
        .Bgra.ToArray( );

    private static int Key( byte[] pixels, int pixel )
    {
        var at = pixel * BytesPerPixel;

        return pixels[at + 2] << 16 | pixels[at + 1] << 8 | pixels[at];
    }

    private static int Key( Rgba color ) => color.R << 16 | color.G << 8 | color.B;

    /// <summary>A solid style in a colour no other shape has, nor any redaction or the board.</summary>
    private static Style Colored( int number )
    {
        var color = new Rgba( ( byte ) (100 + number * 7), 200, ( byte ) (50 + number * 5) );

        return new( color, 6, color, 1, LineCap.Round, LineJoin.Round );
    }

    private static RectangleShape Box( int number, float left, float top ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( left, top ), 0 ),
        Style = Colored( number ),
        Size = new( 30, 24 )
    };

    private static LineShape Line( int number, float left, float top ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( left, top ), 0 ),
        Style = Colored( number ),
        Start = new( 0, 0 ),
        End = new( 44, 20 )
    };

    private static RedactionShape Redaction( float left, float top, RedactionMode mode ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( left, top ), 0 ),
        Style = Colored( 0 ),
        Area = new( RedactionAreaKind.Rectangle, new( 50, 40 ) ),
        Mode = mode
    };
}
