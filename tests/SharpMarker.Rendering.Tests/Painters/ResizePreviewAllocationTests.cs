using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// A frame of a resize preview resolves each target once, however many times damage, painting and text references ask for it, so resizing a
/// selection of long strokes allocates one point array a target a frame, not one for each question.
/// </summary>
public sealed class ResizePreviewAllocationTests
{
    private const int Strokes = 60;

    private const int PointsPerStroke = 200;

    private const int MeasuredFrames = 20;

    /// <summary>A stroke's resized point array, eight bytes a point.</summary>
    private const long PointArrayBytes = PointsPerStroke * 8;

    [Fact]
    public void ResizingASelectionOfLongStrokesResolvesEachTargetOnceAFrame( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var (app, frames) = ResizeFrames( text );
        using var composer = new FrameComposer( text );
        using var target = new SkiaSharp.SKBitmap( 800, 600, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Premul );
        var viewport = app.State.Viewport;
        foreach ( var frame in frames )
        {
            composer.Render( target, frame, viewport );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            foreach ( var frame in frames )
            {
                composer.Render( target, frame, viewport );
            }
        } );

        var perTarget = bytes / (MeasuredFrames * Strokes);
        Assert.True( perTarget < 2 * PointArrayBytes, $"Each target allocated {perTarget} bytes a frame, against a {PointArrayBytes}-byte point array." );
    }

    /// <summary>The frames of a drag on the selection's corner grip, built before anything is measured.</summary>
    private static (InteractionController App, ImmutableArray<DisplayNode>[] Frames) ResizeFrames( SkiaTextLayoutEngine text )
    {
        var session = Session.Create( );
        var style = session.Tools.StyleFor( Tool.Pen );
        var strokes = Enumerable
            .Range( 0, Strokes )
            .Select( index => ( Shape ) Stroke( style, index ) )
            .ToImmutableArray( );

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = strokes }] } };
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), text, new( 800, 600 ), session );
        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.SelectAllObjects );
        var grip = app
            .Build( )
            .Single( node => node.Key.Owner == "selection:se" ).Bounds.Center;

        app.Handle( new PointerButton( 0, grip, MouseButton.Left, true, Modifiers.None ) );
        var frames = new ImmutableArray<DisplayNode>[MeasuredFrames];
        for ( var index = 0; index < MeasuredFrames; index++ )
        {
            app.Handle( new PointerMoved( index + 1, new( grip.X + index + 1, grip.Y + index + 1 ), PointerButtons.Left, Modifiers.None ) );
            frames[index] = app.Build( );
        }

        return (app, frames);
    }

    private static StrokeShape Stroke( Style style, int index ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 40 + index % 10 * 60, 40 + index / 10 * 70 ), 0 ),
        Style = style,
        Points = [.. Enumerable.Range( 0, PointsPerStroke ).Select( point => new Point2( point * 0.25f, MathF.Sin( point * 0.1f ) * 20 ) )]
    };
}
