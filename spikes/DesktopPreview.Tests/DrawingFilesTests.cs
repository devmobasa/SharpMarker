using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class DrawingFilesTests
{
    [AvaloniaFact]
    public async Task SavingAndReopeningMixedInkPreservesEditingAndBothHistoryDirections( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        Draw( session, CommandNames.EnterRectangleMode );
        Draw( session, CommandNames.EnterArrowMode );
        Draw( session, CommandNames.EnterPenMode );
        Draw( session, CommandNames.EnterHighlighterMode );
        session.Execute( CommandNames.Undo );
        var snapshot = session.Snapshot;
        Assert.True( session.HasChanges );
        var path = directory.File( "mixed.wayscriber" );
        await Task.Run( ( ) => SavedDrawings.Save( path, snapshot ), TestContext.Current.CancellationToken );
        session.MarkSaved( snapshot );
        Assert.False( session.HasChanges );
        var restored = await Task.Run( ( ) => SavedDrawings.Load( path ), TestContext.Current.CancellationToken );
        using var reopened = new PreviewSession( );
        reopened.Restore( restored );
        Assert.False( reopened.HasChanges );
        Assert.Equal( snapshot.Info, reopened.Snapshot.Info );
        Assert.Equal( snapshot.Tools.CurrentTool, reopened.Snapshot.Tools.CurrentTool );
        Assert.Equal( snapshot.Tools.Styles.OrderBy( pair => pair.Key ), reopened.Snapshot.Tools.Styles.OrderBy( pair => pair.Key ) );
        Assert.Equal( snapshot.Document.Active.Shapes.Select( shape => shape.Id ), reopened.Controller.State.Scene.Shapes.Select( shape => shape.Id ) );
        Assert.Equal( 3, reopened.Controller.State.Scene.Shapes.Length );
        reopened.Execute( CommandNames.Redo );
        Assert.Equal( 4, reopened.Controller.State.Scene.Shapes.Length );
        reopened.Execute( CommandNames.Undo );
        reopened.Execute( CommandNames.Undo );
        Assert.Equal( 2, reopened.Controller.State.Scene.Shapes.Length );
        Assert.True( reopened.HasChanges );
    }

    [AvaloniaFact]
    public async Task PngContainsCommittedInkAtRetinaResolutionWithoutDraftChromeOrDesktopPixels( )
    {
        using var session = new PreviewSession( );
        session.Resize( new( 600, 400 ), 2 );
        Draw( session, CommandNames.EnterRectangleMode );
        session.Handle( new PointerButton( session.Now, new( 30, 30 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 70, 70 ), PointerButtons.Left, Modifiers.None ) );
        session.Controller.Tell( "This notice must not be exported" );
        var snapshot = session.Snapshot;
        var viewport = session.Controller.State.Viewport;
        var png = await Task.Run( ( ) => PreviewDrawingFiles.RenderPng( snapshot, viewport, 2 ), TestContext.Current.CancellationToken );
        using var bitmap = SKBitmap.Decode( png );
        Assert.Equal( 1200, bitmap.Width );
        Assert.Equal( 800, bitmap.Height );
        Assert.True( bitmap.GetPixel( 320, 400 ).Alpha > 0 );
        Assert.Equal( ( byte ) 0, bitmap.GetPixel( 40, 400 ).Alpha );
        Assert.Equal( ( byte ) 0, bitmap.GetPixel( 60, 60 ).Alpha );
        Assert.Equal( ( byte ) 0, bitmap.GetPixel( 600, 760 ).Alpha );
        Assert.True( session.Controller.HasGesture );
    }

    private static void Draw( PreviewSession session, string command )
    {
        session.Execute( command );
        session.Handle( new PointerButton( session.Now, new( 160, 160 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 360, 300 ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 360, 300 ), MouseButton.Left, false, Modifiers.None ) );
    }
}
