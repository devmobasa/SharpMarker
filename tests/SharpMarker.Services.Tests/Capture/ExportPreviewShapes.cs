using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Services.Tests;

/// <summary>A busy page laid out over an area the same way every time: strokes, highlighter, shapes, arrows, callouts, text and images.</summary>
internal static class ExportPreviewShapes
{
    private const int Seed = 17;

    private const int Strokes = 160;

    private const int StrokePoints = 48;

    private const int Highlights = 24;

    private const int Boxes = 24;

    private const int Ellipses = 16;

    private const int Arrows = 20;

    private const int Callouts = 12;

    private const int Texts = 16;

    private static readonly ToolSettings Tools = ToolSettings.Create( );

    private static readonly ImmutableArray<Rgba> Inks =
    [
        new( 220, 38, 38 ), new( 37, 99, 235 ), new( 22, 163, 74 ), new( 234, 179, 8 ), new( 147, 51, 234 ), new( 15, 23, 42 ), new( 249, 115, 22 )
    ];

    private static readonly ImmutableArray<string> Words = ["Export", "review", "Ω preview", "4K", "注释", "pixels", "halo", "Résumé"];

    public static ImmutableArray<Shape> Busy( Size2 area, ImmutableArray<AssetInfo> images )
    {
        var random = new Random( Seed );
        var shapes = ImmutableArray.CreateBuilder<Shape>( );

        // ink
        for ( var index = 0; index < Strokes; index++ )
        {
            shapes.Add( Stroke( random, area, StrokeKind.Pen, Tool.Pen ) );
        }

        for ( var index = 0; index < Highlights; index++ )
        {
            shapes.Add( Stroke( random, area, StrokeKind.Highlighter, Tool.Highlighter ) );
        }

        // shapes
        for ( var index = 0; index < Boxes; index++ )
        {
            shapes.Add( Box( random, area ) );
        }

        for ( var index = 0; index < Ellipses; index++ )
        {
            shapes.Add( Ellipse( random, area ) );
        }

        for ( var index = 0; index < Arrows; index++ )
        {
            shapes.Add( Arrow( random, area ) );
        }

        // labels
        for ( var index = 0; index < Callouts; index++ )
        {
            shapes.Add( Callout( random, area, index + 1 ) );
        }

        for ( var index = 0; index < Texts; index++ )
        {
            shapes.Add( Text( random, area, Words[index % Words.Length] ) );
        }

        // images
        foreach ( var image in images )
        {
            shapes.Add( Image( image, At( random, area ), new( image.Width, image.Height ) ) );
        }

        return shapes.ToImmutable( );
    }

    public static ImageShape Image( AssetInfo image, Point2 origin, Size2 size ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( origin, 0 ),
        Style = Tools.StyleFor( Tool.Image ),
        Asset = image.Id,
        Size = size
    };

    private static StrokeShape Stroke( Random random, Size2 area, StrokeKind kind, Tool tool )
    {
        var start = At( random, area );
        var points = ImmutableArray.CreateBuilder<Point2>( StrokePoints );
        var x = start.X;
        var y = start.Y;
        var heading = random.NextSingle( ) * MathF.Tau;
        for ( var point = 0; point < StrokePoints; point++ )
        {
            heading += (random.NextSingle( ) - .5f) * .6f;
            x += MathF.Cos( heading ) * 9;
            y += MathF.Sin( heading ) * 9;
            points.Add( new( x, y ) );
        }

        var style = Tools.StyleFor( tool ) with { Stroke = Ink( random ), Width = 2 + random.Next( 14 ) };

        return new( )
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = style,
            Points = points.MoveToImmutable( ),
            Kind = kind
        };
    }

    private static RectangleShape Box( Random random, Size2 area )
    {
        var fill = random.Next( 2 ) == 0 ? Ink( random ) with { A = 96 } : ( Rgba? ) null;
        var style = Tools.StyleFor( Tool.Rectangle ) with { Stroke = Ink( random ), Fill = fill, Width = 3 + random.Next( 6 ) };

        return new( )
        {
            Id = ShapeId.New( ),
            Placement = new( At( random, area ), random.NextSingle( ) * 40 - 20 ),
            Style = style,
            Size = new( 40 + random.Next( 360 ), 30 + random.Next( 220 ) ),
            CornerRadius = random.Next( 3 ) * 8
        };
    }

    private static EllipseShape Ellipse( Random random, Size2 area ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( At( random, area ), 0 ),
        Style = Tools.StyleFor( Tool.Ellipse ) with { Stroke = Ink( random ), Opacity = .5f + random.NextSingle( ) / 2 },
        Size = new( 30 + random.Next( 300 ), 30 + random.Next( 200 ) )
    };

    private static ArrowShape Arrow( Random random, Size2 area ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = Tools.StyleFor( Tool.Arrow ) with { Stroke = Ink( random ) },
        Start = At( random, area ),
        End = At( random, area ),
        ArrowStyle = ( ArrowStyle ) random.Next( 3 ),
        Bend = random.NextSingle( ) * 60 - 30
    };

    private static CalloutShape Callout( Random random, Size2 area, int number ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( At( random, area ), 0 ),
        Style = Tools.StyleFor( Tool.Callout ) with { Stroke = Ink( random ) },
        Number = number
    };

    private static TextShape Text( Random random, Size2 area, string text ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( At( random, area ), 0 ),
        Style = Tools.StyleFor( Tool.Text ) with { Stroke = Ink( random ) },
        Text = text,
        TextStyle = new( FontNames.Sans, 18 + random.Next( 40 ), Halo: random.Next( 2 ) == 0 )
    };

    private static Point2 At( Random random, Size2 area ) => new( random.NextSingle( ) * area.Width, random.NextSingle( ) * area.Height );

    private static Rgba Ink( Random random ) => Inks[random.Next( Inks.Length )];
}
