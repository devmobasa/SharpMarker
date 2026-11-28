using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class OutputPresentationTests
{
    [AvaloniaFact]
    public void SeparateViewportsRenderTheSameDrawingAtIndependentScalesAndRetainDamage( )
    {
        using var session = new PreviewSession( );
        session.Resize( new( 1200, 640 ), 1 );
        session.Execute( CommandNames.EnterRectangleMode );
        Rectangle( session, new( 140, 200 ), new( 240, 330 ) );
        Rectangle( session, new( 680, 200 ), new( 800, 330 ) );
        var snapshot = session.Snapshot;
        var leftView = new Viewport( new( 600, 520 ) );
        var rightView = new Viewport( new( 420, 520 ) ) { SurfaceOffset = new( 600, 0 ) };
        using var left = Presenter( session );
        using var right = Presenter( session );
        left.Resize( leftView.Size, 1.25f );
        right.Resize( rightView.Size, 2 );
        var scene = session.Controller.PageNodes( session.Controller.ActivePage, session.Controller.State.Viewport.Size );
        Assert.NotNull( left.Render( scene, leftView ).DeviceDamage );
        Assert.NotNull( right.Render( scene, rightView ).DeviceDamage );

        Assert.Equal( (750, 650), (left.Target!.Width, left.Target.Height) );
        Assert.Equal( (840, 1040), (right.Target!.Width, right.Target.Height) );
        Assert.Equal( SKAlphaType.Premul, right.Target.AlphaType );
        Assert.True( left.Target.GetPixel( 175, 325 ).Alpha > 0 );
        Assert.True( right.Target.GetPixel( 160, 520 ).Alpha > 0 );
        Assert.Equal( 0, right.Target.GetPixel( 280, 520 ).Alpha );
        Assert.Null( left.Render( scene, leftView ).DeviceDamage );
        Assert.Null( right.Render( scene, rightView ).DeviceDamage );
        Assert.Same( snapshot, session.Snapshot );

        session.Execute( CommandNames.Undo );
        var changedScene = session.Controller.PageNodes( session.Controller.ActivePage, session.Controller.State.Viewport.Size );
        Assert.NotNull( right.Render( changedScene, rightView ).DeviceDamage );
        Assert.Equal( 0, right.Target.GetPixel( 160, 520 ).Alpha );
        Assert.True( left.Target.GetPixel( 175, 325 ).Alpha > 0 );
        Assert.Single( session.Snapshot.Document.Active.Shapes );

        var rightRaster = right.Target;
        var moved = rightView with { SurfaceOffset = default };
        Assert.NotNull( right.Render( changedScene, moved ).DeviceDamage );
        Assert.Same( rightRaster, right.Target );
        Assert.True( right.Target.GetPixel( 280, 520 ).Alpha > 0 );
    }

    [AvaloniaFact]
    public void ReplacingOrDisposingOneOutputRetiresOnlyItsOwnRaster( )
    {
        using var session = new PreviewSession( );
        using var left = Presenter( session );
        using var right = Presenter( session );
        var viewport = new Viewport( new( 400, 300 ) );
        var scene = session.Controller.PageNodes( session.Controller.ActivePage, viewport.Size );
        left.Resize( viewport.Size, 1 );
        right.Resize( viewport.Size, 2 );
        left.Render( scene, viewport );
        right.Render( scene, viewport );
        var leftTarget = left.Target!;
        var retired = right.Target!;

        right.Resize( new( 390, 290 ), 1.25f );
        Assert.Equal( 0, retired.Handle );
        Assert.Same( leftTarget, left.Target );
        Assert.NotEqual( 0, leftTarget.Handle );
        var replacement = right.Target!;
        right.Dispose( );
        right.Dispose( );
        Assert.Equal( 0, replacement.Handle );
        Assert.Null( right.Target );
        Assert.Throws<ObjectDisposedException>( ( ) => right.Resize( viewport.Size, 2 ) );
        Assert.Null( left.Render( scene, viewport ).DeviceDamage );
    }

    [AvaloniaFact]
    public void PrimaryPreviewUsesTheComposersRoundingAtFractionalScale( )
    {
        using var session = new PreviewSession( );
        var size = new Size2( 400.1f, 320.1f );
        session.Resize( size, 1.25f );
        var target = session.Target!;
        Assert.Equal( (500, 400), (target.Width, target.Height) );
        Assert.NotNull( session.Render( ).DeviceDamage );

        session.Resize( size, 1.25f );
        Assert.Same( target, session.Target );
    }

    [AvaloniaFact]
    public void AnOutputUnderOneDevicePixelHasNoRasterUntilItGrows( )
    {
        using var session = new PreviewSession( );
        using var output = Presenter( session );
        output.Resize( new( 0.4f, 300 ), 1 );
        Assert.Null( output.Target );

        output.Resize( new( 300, 0.3f ), 1.25f );
        Assert.Null( output.Target );
        output.Resize( new( 300, 0.4f ), 1.25f );
        Assert.Equal( (375, 1), (output.Target!.Width, output.Target.Height) );
    }

    [AvaloniaFact]
    public void ACanvasNarrowerThanOneDevicePixelSkipsPresentingUntilItGrows( )
    {
        var session = new PreviewSession( );
        using var canvas = new PreviewCanvas( session )
        {
            Width = 0.4,
            Height = 120,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        var window = new Window { Width = 200, Height = 200, Content = canvas, UseLayoutRounding = false };
        try
        {
            window.Show( );
            canvas.Resume( );
            Dispatcher.UIThread.RunJobs( );
            Assert.True( canvas.Bounds.Width is > 0 and < 0.5 );
            Assert.Null( canvas.Bitmap );

            canvas.Width = 120;
            Dispatcher.UIThread.RunJobs( );
            canvas.RequestFrame( );
            Dispatcher.UIThread.RunJobs( );
            Assert.Equal( new PixelSize( 120, 120 ), canvas.Bitmap!.PixelSize );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    private static PreviewOutputPresentation Presenter( PreviewSession session ) =>
        new( FrameComposer.ForController( session.Controller, _ => null ) );

    private static void Rectangle( PreviewSession session, Point2 start, Point2 end )
    {
        session.Handle( new PointerButton( session.Now, start, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, end, PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, end, MouseButton.Left, false, Modifiers.None ) );
    }
}
