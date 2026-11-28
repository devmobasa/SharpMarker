using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// The copy flash is chrome only. A capture frame shown while it flashes holds nothing of the overlay, and the eyedropper, which reads what the
/// overlay shows, ends it before it reads, so neither a capture nor a pick ever takes its pixels.
/// </summary>
[Collection( "Native environment" )]
public sealed class CopyFlashCaptureTests
{
    private static readonly Rgba Board = new( 250, 250, 250 );

    /// <summary>The dark chrome's default accent, Tessera's token accent, which the copy flash outlines in.</summary>
    private static readonly Rgba Accent = new( 32, 114, 213 );

    [Fact]
    public void NeitherACaptureFrameNorTheEyedropperShowsTheFlash( )
    {
        using var f = new RuntimeFixture( board: Board, session: WithRectangle( ) );
        f.Server.EnterPointer( 390, 170 );
        f.Pump( );
        f.Controller.Execute( CommandNames.EnterSelectMode );
        f.Controller.Execute( CommandNames.SelectAllObjects );

        var copy = Assert.Single( f.Controller
            .Execute( CommandNames.CopyShapes )
            .Effects.OfType<CopyShapes>( ) );

        var copied = new CopiedShapes( f.Controller.State.Scene.Id, copy.Shapes, false, true );
        f.Controller.Handle( new Completed( 0, copy.Operation, OperationCompletion.Of<ShapeClipboardResult>( copied ) ) );
        f.Runtime.RequestFrame( );
        f.Pump( );

        var outline = Assert.Single( f.Controller.Build( ), node => node.Payload is CopyFlashVisual )
            .Payload as CopyFlashVisual;

        var edge = OnLeftEdge( outline!.Outline.TopLeft, outline.Outline.BottomLeft );
        Assert.Equal( Accent, f.Runtime.ShownPixel( edge ) );

        Assert.True( f.Runtime.SuppressForCapture( new( 1 ), _ => { } ) );
        f.Pump( );
        Assert.True( f.Runtime.CommittedClear( ) );
        Assert.Null( f.Runtime.ShownPixel( edge ) );
        f.Runtime.CompleteCapture( new( 1 ) );
        f.Pump( );
        Assert.Equal( Accent, f.Runtime.ShownPixel( edge ) );

        // The eyedropper's hint and loupe stay clear of the left edge with the pointer at the right.
        f.Controller.Execute( CommandNames.PickScreenColor );
        f.Runtime.RequestFrame( );
        f.Pump( );
        Assert.Equal( Board, f.Runtime.ShownPixel( edge ) );
    }

    /// <summary>A session whose page holds one rectangle, clear of the toolbar and the status bar.</summary>
    private static Session WithRectangle( )
    {
        var session = Session.Create( );
        var rectangle = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 60, 110 ), 0 ),
            Size = new( 280, 70 ),
            Style = session.Tools.StyleFor( Tool.Rectangle )
        };

        return session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [rectangle] }] } };
    }

    /// <summary>The middle of the pixel the outline's left edge passes through, a quarter of the way down, clear of the selection's handles.</summary>
    private static Point2 OnLeftEdge( Point2 top, Point2 bottom ) => new( MathF.Floor( top.X ) + 0.5f, top.Y + (bottom.Y - top.Y) / 4 );
}
