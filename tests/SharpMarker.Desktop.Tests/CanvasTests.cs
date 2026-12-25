using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using MouseButton = Avalonia.Input.MouseButton;

namespace SharpMarker.Desktop.Tests;

public sealed class CanvasTests
{
    [AvaloniaFact]
    public void EscapeOnTheCanvasCancelsAnUnfinishedStrokeFirstThenHidesCommittedInkLikeLinux( )
    {
        var time = new ManualTimeProvider( );
        var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = 600, Height = 400, Content = canvas };
        session.HideRequested += window.Hide;
        try
        {
            window.Show( );
            canvas.Resume( );
            session.AddTestScene( );
            window.MouseDown( new( 40, 40 ), MouseButton.Left );
            window.MouseMove( new( 80, 80 ) );
            Assert.True( session.Controller.HasGesture );
            Escape( window );
            Assert.True( window.IsVisible );
            window.MouseUp( new( 80, 80 ), MouseButton.Left );
            Assert.Single( session.Controller.State.Scene.Shapes );
            Escape( window );
            Assert.True( window.IsVisible );
            time.Advance( TimeSpan.FromMilliseconds( 400 ) );
            Escape( window );
            Assert.False( window.IsVisible );
            Assert.Single( session.Controller.State.Scene.Shapes );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void RealPointerDeliveryUsesLogicalCoordinatesAndFocusLossCancelsTheGesture( )
    {
        var session = new PreviewSession( );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = 600, Height = 400, Content = canvas };
        try
        {
            window.Show( );
            canvas.Resume( );
            Dispatcher.UIThread.RunJobs( );
            session.Execute( CommandNames.EnterRectangleMode );
            window.MouseDown( new( 160, 160 ), MouseButton.Left );
            window.MouseMove( new( 360, 300 ) );
            window.MouseUp( new( 360, 300 ), MouseButton.Left );
            Dispatcher.UIThread.RunJobs( );
            Assert.Single( session.Controller.State.Scene.Shapes );
            Assert.True( canvas.PointerSamples >= 1 );
            Assert.True( session.Target!.GetPixel( 160, 200 ).Alpha > 0 );
            Assert.Equal( ( byte ) 0, session.Target.GetPixel( 80, 200 ).Alpha );

            window.MouseDown( new( 40, 40 ), MouseButton.Left );
            window.MouseMove( new( 80, 80 ) );
            canvas.CancelInput( );
            window.MouseUp( new( 80, 80 ), MouseButton.Left );
            Assert.False( session.Controller.HasGesture );
            Assert.Single( session.Controller.State.Scene.Shapes );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    /// <summary>
    /// The first frame of a switch paints the page opened. The time that takes is added to the motion, so that it runs its whole length on screen.
    /// </summary>
    [AvaloniaFact]
    public void ASwitchMovesForItsWholeTimeFromTheFirstFrameTheCanvasShows( )
    {
        var time = new ManualTimeProvider( );
        var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = 600, Height = 400, Content = canvas };
        try
        {
            window.Show( );
            canvas.Resume( );
            session.Execute( CommandNames.SwitchBoard, BoardId.Whiteboard );
            session.Execute( CommandNames.NewScene );
            Dispatcher.UIThread.RunJobs( );
            time.Advance( TimeSpan.FromMilliseconds( 1000 ) );
            Assert.False( MovesBetweenPages( session ) );

            var paints = 0;
            canvas.FrameCopied += ( ) =>
            {
                if ( paints++ == 0 )
                {
                    time.Advance( TimeSpan.FromMilliseconds( 90 ) );
                }
            };

            session.Execute( CommandNames.PreviousScene );
            canvas.RequestFrame( );
            Dispatcher.UIThread.RunJobs( );
            Assert.True( paints > 0 );

            time.Advance( TimeSpan.FromMilliseconds( 143 ) );
            Assert.True( MovesBetweenPages( session ) );

            time.Advance( TimeSpan.FromMilliseconds( 1 ) );
            Assert.False( MovesBetweenPages( session ) );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    private static bool MovesBetweenPages( PreviewSession session ) => session.Controller.Build( ).Any( node => node.Payload is PageTransitionVisual );

    private static void Escape( Window window )
    {
        window.KeyPress( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );
        window.KeyRelease( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );
    }
}
