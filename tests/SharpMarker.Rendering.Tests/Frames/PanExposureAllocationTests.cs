using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// A cached pan moves the kept pixels and paints only the strips it exposes; painting the document over what the kept pixels leave uncovered
/// belongs to a zoom out's margin. Painting the whole document under a pan's strips as well made a pan frame over nine blur redactions
/// allocate about 93 KB instead of about 3 KB, and take many times as long.
/// </summary>
public sealed class PanExposureAllocationTests
{
    private const int Width = 900;

    private const int Height = 700;

    private const int Redactions = 9;

    private const int RedactionColumns = 3;

    private const int MeasuredFrames = 20;

    /// <summary>How far each frame of the drag moves the view, in pixels.</summary>
    private const float PanPixels = 3;

    /// <summary>About three times what a pan frame over the redactions allocates, and under a tenth of what painting the whole document took.</summary>
    private const long BudgetBytesPerFrame = 8 * 1024;

    /// <summary>A refresh rate high enough that the composer keeps every gesture frame cached.</summary>
    private const double FastRefreshHz = 1_000_000;

    private static readonly AssetId Desktop = new( new string( 'b', 64 ) );

    [Fact]
    public void ACachedPanOverBlurRedactionsPaintsOnlyTheStripsItExposes( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var png = ScenePngBuilder.Image( Width, Height, PngColor.Rgb, ScenePixels.Pattern );
        using var composer = new FrameComposer( text, _ => png );
        using var target = new SKBitmap( Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        var nodes = ComposerTests.Frame( BlurRedactions( ), backdrop: Backdrop.Live );
        var zoomed = new Viewport( new( Width, Height ) ) { Frozen = new( Desktop, true ) }.ZoomAt( 2, new( Width / 2f, Height / 2f ) );
        var views = Pans( zoomed );
        composer.Render( target, nodes, zoomed, refreshHz: FastRefreshHz );
        PanThrough( composer, target, nodes, views );

        var bytes = AllocationMeasurement.Minimum( ( ) => PanThrough( composer, target, nodes, views ) );

        var perFrame = bytes / MeasuredFrames;
        Assert.True( perFrame < BudgetBytesPerFrame, $"A pan frame allocated {perFrame} bytes, against a budget of {BudgetBytesPerFrame}." );
    }

    private static void PanThrough( FrameComposer composer, SKBitmap target, ImmutableArray<DisplayNode> nodes, Viewport[] views )
    {
        foreach ( var view in views )
        {
            composer.Render( target, nodes, view, transientView: true, refreshHz: FastRefreshHz );
        }
    }

    /// <summary>The views of a held drag: small steps to and fro across, and on down the page.</summary>
    private static Viewport[] Pans( Viewport zoomed )
    {
        var views = new Viewport[MeasuredFrames];
        var view = zoomed;
        for ( var frame = 0; frame < MeasuredFrames; frame++ )
        {
            view = view.PanBy( new( frame % 2 == 0 ? PanPixels : -PanPixels, PanPixels ) );
            views[frame] = view;
        }

        return views;
    }

    /// <summary>Nine blur redactions in a grid across the page, which a pan's exposure paints from the desktop beneath.</summary>
    private static ImmutableArray<Shape> BlurRedactions( )
    {
        var style = Session
            .Create( )
            .Tools.StyleFor( Tool.Redaction );

        return [.. Enumerable.Range( 0, Redactions ).Select( index => Blur( style, index ) )];
    }

    private static RedactionShape Blur( Style style, int index ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 60 + index % RedactionColumns * 260, 60 + index / RedactionColumns * 200 ), 0 ),
        Style = style,
        Area = new( RedactionAreaKind.Rectangle, new( 180, 120 ) ),
        Mode = RedactionMode.Blur
    };
}
