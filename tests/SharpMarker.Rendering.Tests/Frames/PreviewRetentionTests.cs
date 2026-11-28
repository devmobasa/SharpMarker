using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The composer keeps a preview's resolved targets only while the preview shows: once a resize or a move is committed or cancelled and its
/// last frame has painted, neither the preview nor the geometry it resolved stays alive through the idle frames after it.
/// </summary>
public sealed class PreviewRetentionTests
{
    private const int StrokePoints = 100_000;

    private const int DragFrames = 6;

    private const int IdleFrames = 100;

    private const int Width = 800;

    private const int Height = 600;

    [Theory]
    [InlineData( "resize", true )]
    [InlineData( "resize", false )]
    [InlineData( "move", true )]
    [InlineData( "move", false )]
    public void AnEndedPreviewKeepsNothingItResolved( string gesture, bool cancel )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        var s = Scenario.StartCanvas( session: LongStrokeSession( ), size: new( Width, Height ) );

        var (preview, resolved) = Drag( s, composer, target, gesture );
        if ( cancel )
        {
            s.Key( TestKeys.Escape );
        }

        s.Release( );
        for ( var index = 0; index < IdleFrames; index++ )
        {
            composer.Render( target, s.App.Build( ), s.App.State.Viewport );
        }

        GC.Collect( );
        GC.WaitForPendingFinalizers( );
        GC.Collect( );

        Assert.False( preview.IsAlive, "The ended preview is still alive." );
        Assert.False( resolved?.IsAlive ?? false, "The geometry the preview resolved is still alive." );
        GC.KeepAlive( s );
    }

    /// <summary>
    /// Drags the stroke, or its selection's corner grip, over a few composed frames, and answers weak references to the last preview shown and
    /// to the points the composer resolved for it; a move resolves none of its own.
    /// </summary>
    [MethodImpl( MethodImplOptions.NoInlining )]
    private static (WeakReference Preview, WeakReference? Resolved) Drag( Scenario s, FrameComposer composer, SKBitmap target, string gesture )
    {
        s.Command( CommandNames.EnterSelectMode );
        var on = OnStroke( );
        var start = on;
        if ( gesture == "resize" )
        {
            s.Command( CommandNames.SelectAllObjects );
            start = s
                .App.Build( )
                .Single( node => node.Key.Owner == "selection:se" ).Bounds.Center;
        }
        else
        {
            s
                .Press( on.X, on.Y )
                .Release( );
        }

        s.Press( start.X, start.Y );
        DocumentVisual? shown = null;
        for ( var index = 1; index <= DragFrames; index++ )
        {
            s.Move( start.X + index * 6, start.Y + index * 4 );
            var frame = s.App.Build( );
            composer.Render( target, frame, s.App.State.Viewport );
            shown = frame
                .Select( node => node.Payload )
                .OfType<DocumentVisual>( )
                .Single( );
        }

        var preview = Assert.IsAssignableFrom<ShapePreviewVisual>( shown!.Preview );
        var stroke = ( Shape ) shown.Nodes[0].Payload;
        var painter = ( ShapePainter ) typeof( FrameComposer ).GetField( "_shapes", BindingFlags.Instance | BindingFlags.NonPublic )!.GetValue( composer )!;
        var resolved = painter.PreviewShape( stroke, preview );

        return (new( preview ), ReferenceEquals( resolved, stroke ) ? null : new( ImmutableCollectionsMarshal.AsArray( (( StrokeShape ) resolved!).Points )! ));
    }

    /// <summary>A point on the stroke, halfway along it.</summary>
    private static Point2 OnStroke( ) => Along( StrokePoints / 2 );

    private static Point2 Along( int index ) => new( 100 + index * 0.006f, 300 + MathF.Sin( index * 0.0001f ) * 50 );

    private static Session LongStrokeSession( )
    {
        var session = Session.Create( );
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Pen ),
            Points = [.. Enumerable.Range( 0, StrokePoints ).Select( Along )]
        };

        return session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [stroke] }] } };
    }
}
