using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.TestSupport;

/// <summary>One thing on a generated page: what it is, the box it is drawn in, and a number that chooses how it looks.</summary>
internal readonly record struct RedactedPiece( int Kind, int Left, int Top, int Width, int Height, int Look )
{
    public Point2 At => new( Left, Top );

    public Point2 End => new( Left + Width, Top + Height );

    public Size2 Size => new( Width, Height );

    public Rgba Color => Look % 2 == 0 ? RedactedShapes.Dark : RedactedShapes.Light;
}

/// <summary>
/// Random pages of ink, pressure ink, text, pictures and redactions of every mode in any order, so that ink lies above and below redactions, a
/// blur lies partly under a Secure one, and redactions lie over each other. A page comes in two versions that differ only in what a Secure or
/// Black-out redaction hides: the pixels beneath the page at least 10 units inside one, and small shapes drawn beneath one, at its centre.
/// </summary>
internal static class RedactedStacks
{
    /// <summary>How far inside a redaction the hidden pixels stay, clear of its antialiased edge and its border.</summary>
    private const int Margin = 10;

    private const float SecretTextSize = 8;

    /// <summary>The colour of the shapes beneath the redactions.</summary>
    public static readonly Rgba Secret = new( 220, 30, 30 );

    /// <summary>Their colour in the changed version of the page.</summary>
    public static readonly Rgba ChangedSecret = new( 30, 60, 220 );

    public static Gen<RedactedPiece[]> Pages => Gen
        .Select( Gen.Int[0, 8], Gen.Int[0, 300], Gen.Int[0, 200], Gen.Int[40, 160], Gen.Int[40, 120], Gen.Int[0, 11],
            ( kind, left, top, width, height, look ) => new RedactedPiece( kind, left, top, width, height, look ) )
        .Array[3, 9]
        .Where( pieces => pieces.Any( piece => ModeOf( piece ) is RedactionMode.Secure or RedactionMode.BlackOut ) );

    /// <summary>The page as it is, or with <paramref name="changed"/>, with everything its redactions hide changed.</summary>
    public static RedactedContent Content( RedactedPiece[] pieces, bool changed )
    {
        var shapes = ImmutableArray.CreateBuilder<Shape>( );
        var hidden = ImmutableHashSet.CreateBuilder<ShapeId>( );
        foreach ( var piece in pieces )
        {
            if ( ModeOf( piece ) is RedactionMode.Secure or RedactionMode.BlackOut )
            {
                foreach ( var secret in Secrets( piece, changed ) )
                {
                    shapes.Add( secret with { Id = IdAt( shapes.Count ) } );
                    hidden.Add( shapes[^1].Id );
                }
            }

            shapes.Add( ShapeOf( piece ) with { Id = IdAt( shapes.Count ) } );
        }

        var page = shapes.ToImmutable( );

        return new( page, Png( page, changed ), RedactedPage.Halos ) { Hidden = hidden.ToImmutable( ) };
    }

    /// <summary>The page before everything on it was moved by the same amount, as a selection of all of it is.</summary>
    public static ImmutableArray<Shape> BeforeMove( ImmutableArray<Shape> shapes ) => [.. shapes.Select( MovedBack )];

    private static Shape MovedBack( Shape shape )
    {
        var origin = shape.Placement.Origin;

        return shape with { Placement = shape.Placement with { Origin = new( origin.X - 23, origin.Y + 17 ) } };
    }

    /// <summary>An id for a place on the page, the same in both versions.</summary>
    private static ShapeId IdAt( int place ) => new( new( place + 1, 0, 0, new byte[8] ) );

    private static Shape ShapeOf( RedactedPiece piece ) => piece.Kind switch
    {
        0 => RedactedShapes.Stroke( piece.At, piece.End, piece.Color ),
        1 => RedactedShapes.PressureStroke( piece.At, piece.End, piece.Color ),
        2 => RedactedShapes.Text( piece.At, "Some words", piece.Color ),
        3 => RedactedShapes.Image( piece.At, piece.Size ),
        _ => Redaction( piece, ModeOf( piece ) ?? RedactionMode.Secure )
    };

    private static RedactionMode? ModeOf( RedactedPiece piece ) => piece.Kind switch
    {
        4 or 5 => RedactionMode.Secure,
        6 => RedactionMode.BlackOut,
        7 => RedactionMode.Blur,
        8 => RedactionMode.Pixelate,
        _ => null
    };

    private static RedactionShape Redaction( RedactedPiece piece, RedactionMode mode ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( piece.At, piece.Look % 3 == 0 ? 0.4f : 0 ),
        Style = Session
            .Create( )
            .Tools.StyleFor( Tool.Redaction ),
        Area = new( piece.Look % 4 == 1 ? RedactionAreaKind.Ellipse : RedactionAreaKind.Rectangle, piece.Size ),
        Mode = mode
    };

    /// <summary>A box and a text at the centre of a redaction, small enough for the smallest one, of the same size in both versions.</summary>
    private static ImmutableArray<Shape> Secrets( RedactedPiece piece, bool changed )
    {
        var center = new Point2( piece.Left + piece.Width / 2f, piece.Top + piece.Height / 2f );
        var color = changed ? ChangedSecret : Secret;

        return
        [
            RedactedShapes.Box( new( center.X - 4, center.Y - 4 ), new( 8, 8 ), color ),
            RedactedShapes.Text( new( center.X - 5, center.Y - 5 ), changed ? "db" : "bd", color, SecretTextSize )
        ];
    }

    private static byte[] Png( ImmutableArray<Shape> shapes, bool changed )
    {
        var hiding = shapes
            .OfType<RedactionShape>( )
            .Where( shape => shape.Mode is RedactionMode.Secure or RedactionMode.BlackOut )
            .ToArray( );

        return ScenePngBuilder.Image( RedactedPage.Width, RedactedPage.Height, PngColor.Rgb, ( x, y ) =>
        {
            var pattern = ScenePixels.Pattern( x, y );
            if ( changed && Array.Exists( hiding, shape => IsWellInside( shape, x + 0.5f, y + 0.5f ) ) )
            {
                return new SKColor( ( byte ) (255 - pattern.Red), ( byte ) (255 - pattern.Green), ( byte ) (255 - pattern.Blue) );
            }

            return pattern;
        } );
    }

    /// <summary>Whether a point lies in the redaction's area made smaller by the margin on every side, turned about its centre as the area is.</summary>
    private static bool IsWellInside( RedactionShape shape, float x, float y )
    {
        var halfWidth = shape.Area.Size.Width / 2;
        var halfHeight = shape.Area.Size.Height / 2;
        var dx = x - shape.Placement.Origin.X - halfWidth;
        var dy = y - shape.Placement.Origin.Y - halfHeight;
        var (sin, cos) = MathF.SinCos( -shape.Placement.Rotation );
        var along = MathF.Abs( dx * cos - dy * sin ) / (halfWidth - Margin);
        var across = MathF.Abs( dx * sin + dy * cos ) / (halfHeight - Margin);

        return shape.Area.Kind == RedactionAreaKind.Ellipse ? along * along + across * across < 1 : along < 1 && across < 1;
    }
}
