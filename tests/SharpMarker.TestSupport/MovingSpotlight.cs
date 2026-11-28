using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.TestSupport;

/// <summary>
/// The moving-spotlight frames whose budget the Rendering tests time under the JIT and the Phase0 harness times in a Native AOT build: 200
/// boxes on a board or over a frozen desktop, and a magnifying lens moving two pixels a frame. Phase0 compiles this same file, so both
/// time the same frames over the same window.
/// </summary>
public static class MovingSpotlight
{
    /// <summary>Under the JIT, the warm-up also keeps managed tiering out of the measured window.</summary>
    public const int WarmupFrames = 128;

    public const int MeasuredFrames = 40;

    public const double SmallP95Milliseconds = 2;

    public const double LargeP95Milliseconds = 4;

    private const double Percentile = 0.95;

    private const int ShapeCount = 200;

    private const int ShapesPerRow = 20;

    private const float ShapeSpacing = 100;

    private const float LensRadius = 180;

    private const float LensMagnification = 2;

    private const float LensFeather = 0.35f;

    private const float LensOpacity = 160 / 255f;

    private const float LensStartX = 900;

    private const float LensStartY = 600;

    private const float LensStep = 2;

    // A frame's damage is the lens where it was and where it is, a step apart, and a few pixels of antialiasing around them.
    private const float DamageMargin = 16;

    private const string FrozenAsset = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private static readonly Rgba Ink = new( 200, 20, 80 );

    private static readonly Rgba Board = new( 250, 250, 250 );

    private static readonly Rect2 SceneBounds = new( 0, 0, 400, 300 );

    private static readonly Size2 BoxSize = new( 60, 40 );

    /// <summary>Scale, logical size, p95 budget in milliseconds, and whether the desktop is frozen.</summary>
    public static IReadOnlyList<(float Scale, int Width, int Height, double Budget, bool Frozen)> Cases { get; } =
    [
        (1f, 1920, 1080, SmallP95Milliseconds, false),
        (2f, 2304, 1296, LargeP95Milliseconds, false),
        (5f / 3f, 2304, 1296, LargeP95Milliseconds, false),
        (2f, 2304, 1296, LargeP95Milliseconds, true)
    ];

    public static Viewport View( int width, int height, bool frozen ) =>
        new( new( width, height ) ) { Frozen = frozen ? new( new AssetId( FrozenAsset ), true ) : null };

    /// <summary>A frozen desktop, an RGBA PNG gradient so the lens samples changing pixels; null when the desktop is live.</summary>
    public static byte[]? Desktop( int width, int height, bool frozen )
    {
        if ( !frozen )
        {
            return null;
        }

        return ScenePngBuilder.Image( width, height, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, ( byte ) (x + y) ) );
    }

    /// <summary>Every frame of the warm-up and the measured window, built before any is timed.</summary>
    public static ImmutableArray<DisplayNode>[] Frames( Size2 size, bool frozen )
    {
        var document = Document( frozen );
        var frames = new ImmutableArray<DisplayNode>[WarmupFrames + MeasuredFrames];
        for ( var index = 0; index < frames.Length; index++ )
        {
            frames[index] = WithLens( document, size, index );
        }

        return frames;
    }

    /// <summary>The largest side a moving lens frame may damage, in device pixels, at <paramref name="scale"/>.</summary>
    public static float MaximumDamageSide( float scale ) => (2 * LensRadius + LensStep + DamageMargin) * scale;

    /// <summary>The 95th percentile of the measured frame times.</summary>
    public static double P95( double[] times )
    {
        var sorted = times.Order( ).ToArray( );

        return sorted[( int ) Math.Ceiling( sorted.Length * Percentile ) - 1];
    }

    private static ImmutableArray<DisplayNode> Document( bool frozen )
    {
        var pen = Session
            .Create( )
            .Tools.StyleFor( Tool.Pen );

        var style = pen with { Stroke = Ink, Fill = Ink };
        var shapes = Enumerable
            .Range( 0, ShapeCount )
            .Select( index => Box( index % ShapesPerRow * ShapeSpacing, index / ShapesPerRow * ShapeSpacing, style ) )
            .ToImmutableArray( );

        var backdrop = frozen ? Backdrop.Live : Backdrop.Of( BoardLook.Transparent, new BoardBackground( Board ) );

        return
        [
            new DisplayNode( new( NodeLayer.Background, "scene", 0 ), SceneBounds, NodeSpace.Screen, backdrop ),
            new DisplayNode( new( NodeLayer.Document, "document", 0 ), default, NodeSpace.World, new DocumentVisual( shapes, null ) )
        ];
    }

    private static DisplayNode Box( float x, float y, Style style )
    {
        var shape = new RectangleShape { Id = ShapeId.New( ), Placement = new( new( x, y ), 0 ), Size = BoxSize, Style = style };

        return new DisplayNode( new( NodeLayer.Document, "shape", 0, shape.Id ), default, NodeSpace.World, shape );
    }

    private static ImmutableArray<DisplayNode> WithLens( ImmutableArray<DisplayNode> document, Size2 size, int index )
    {
        var lens = new PresentationVisual( PresentationKind.Spotlight, new( LensStartX + index * LensStep, LensStartY ), LensRadius, LensOpacity )
        {
            Magnification = LensMagnification,
            Feather = LensFeather
        };

        return document.Add( new( new( NodeLayer.Presentation, "spotlight", 0 ), new( 0, 0, size.Width, size.Height ), NodeSpace.Screen, lens ) );
    }
}
