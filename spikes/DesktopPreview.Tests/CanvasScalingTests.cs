using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SharpMarker.Config;
using SkiaSharp;
using MouseButton = Avalonia.Input.MouseButton;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class CanvasScalingTests
{
    [AvaloniaTheory]
    [InlineData( 1, false )]
    [InlineData( 1.25, false )]
    [InlineData( 1.5, false )]
    [InlineData( 2, false )]
    [InlineData( 1, true )]
    [InlineData( 1.25, true )]
    [InlineData( 1.5, true )]
    [InlineData( 2, true )]
    public void FinalCanvasMatchesComposerAfterResizeScaleTextAndSelectionEdits( double scale, bool scaleFirst )
    {
        using var host = new EditingTestHost( );
        host.Width( "24" );
        host.Rectangle( new( 80, 350 ), new( 220, 450 ) );
        host.Session.Execute( CommandNames.EnterTextMode );
        host.ClickAt( new( 400, 450 ) );
        host.Window.KeyTextInput( "Retina text" );
        host.Key( Key.Return );
        host.Click( "tool.select" );
        host.ClickAt( new( 80, 370 ) );
        host.Drag( new( 80, 370 ), new( 130, 420 ) );
        var handle = Assert.Single( host.Session.Controller.Build( ), node => node.Key.Owner == "selection:se" ).Bounds.Center;
        host.Drag( new( handle.X, handle.Y ), new( handle.X + 40, handle.Y + 30 ) );

        if ( scaleFirst )
        {
            ChangeScale( host, scale );
        }

        host.Window.Width += ResizeStep;
        host.Window.Height += ResizeStep;
        host.Canvas.RequestFrame( );
        EditingTestHost.Pump( );
        if ( !scaleFirst )
        {
            ChangeScale( host, scale );
        }

        using var displayed = CaptureCanvas( host.Canvas, scale );
        var composed = host.Session.Target!;
        Assert.Equal( composed.Width, displayed.Width );
        Assert.Equal( composed.Height, displayed.Height );
        Assert.True( composed.GetPixel( ( int ) (130 * scale), ( int ) (450 * scale) ).Alpha > 0 );
        AssertMatchingRegion( composed, displayed, new( new Point( 110, 380 ), new Point( 550, 580 ) ), scale );
    }

    private static void ChangeScale( EditingTestHost host, double scale )
    {
        host.Window.SetRenderScaling( scale );
        host.Canvas.RequestFrame( );
        EditingTestHost.Pump( );
    }

    private static void AssertMatchingRegion( SKBitmap composed, SKBitmap displayed, Rect region, double scale )
    {
        Assert.True( region.Right * scale <= composed.Width );
        Assert.True( region.Bottom * scale <= composed.Height );
        for ( var y = ( int ) (region.Top * scale); y < region.Bottom * scale; y++ )
        {
            for ( var x = ( int ) (region.Left * scale); x < region.Right * scale; x++ )
            {
                Assert.Equal( composed.GetPixel( x, y ), displayed.GetPixel( x, y ) );
            }
        }
    }

    [AvaloniaTheory]
    [InlineData( 1 )]
    [InlineData( 1.25 )]
    [InlineData( 1.5 )]
    [InlineData( 2 )]
    public void DisplayedInkMatchesPointerAtCornersAndCentre( double scale )
    {
        var session = new PreviewSession( );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = CanvasWidth, Height = CanvasHeight, Content = canvas };
        try
        {
            window.SetRenderScaling( scale );
            window.Show( );
            canvas.Resume( );
            Dispatcher.UIThread.RunJobs( );
            session.Execute( CommandNames.EnterRectangleMode );
            Point[] points =
            [
                new( 40, 40 ),
                new( 540, 40 ),
                new( 40, 340 ),
                new( 540, 340 ),
                new( 300, 200 )
            ];
            foreach ( var point in points )
            {
                window.MouseDown( point, MouseButton.Left );
                window.MouseMove( point + new Vector( RectangleSize, RectangleSize ) );
                window.MouseUp( point + new Vector( RectangleSize, RectangleSize ), MouseButton.Left );
            }

            Dispatcher.UIThread.RunJobs( );
            using var displayed = CaptureCanvas( canvas, scale );
            foreach ( var point in points )
            {
                var x = ( int ) (point.X * scale);
                var y = ( int ) ((point.Y + RectangleSize / 2) * scale);
                Assert.True( session.Target!.GetPixel( x, y ).Alpha > 0, $"Composer must paint the pointer at {point}, scale {scale}." );
                Assert.True( displayed.GetPixel( x, y ).Alpha > 0, $"Displayed ink must follow the pointer at {point}, scale {scale}." );
            }
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    private static SKBitmap CaptureCanvas( PreviewCanvas canvas, double scale )
    {
        var pixels = new PixelSize( ( int ) (canvas.Bounds.Width * scale), ( int ) (canvas.Bounds.Height * scale) );
        using var rendered = new RenderTargetBitmap( pixels, new Vector( LogicalDpi * scale, LogicalDpi * scale ) );
        rendered.Render( canvas );
        using var stream = new MemoryStream( );
        rendered.Save( stream, new PngBitmapEncoderOptions( ) );

        return SKBitmap.Decode( stream.ToArray( ) );
    }

    private const int CanvasWidth = 600;

    private const int CanvasHeight = 400;

    private const int RectangleSize = 20;

    private const double LogicalDpi = 96;

    private const int ResizeStep = 40;
}
