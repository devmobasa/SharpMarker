using Avalonia;
using Avalonia.Controls;
using SharpMarker.Domain;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private readonly StackPanel _captureAccess = new( ) { IsVisible = false };

    internal bool IsCaptureAccessMissing => _session.IsCaptureAccessMissing;

    internal void RetryCapture( ) => _session.RetryScreenCapture( );

    internal void OpenCaptureSettings( ) => _ = _session.OpenCaptureSettingsAsync( );

    private void RememberCaptureWindow( )
    {
        try
        {
            _session.ScreenCapture?.RememberActiveWindow( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( "The active capture window could not be remembered: " + error.Message );
        }
    }

    private PreviewCaptureTarget? CaptureTarget( )
    {
        RefreshDisplays( );
        if ( _screen is not { } screen )
        {
            return null;
        }

        var width = checked(( int ) Math.Round( screen.LogicalSize.Width * screen.BackingScale ));
        var height = checked(( int ) Math.Round( screen.LogicalSize.Height * screen.BackingScale ));

        return new( checked(( uint ) screen.Id), width, height, Environment.ProcessId );
    }

    private Control CapturePermissionControls( )
    {
        _captureAccess.Children.Add( Row( ("Open Screen Recording settings…", ( ) => _ = _session.OpenCaptureSettingsAsync( )),
            ("Retry capture", _session.RetryScreenCapture) ) );

        return _captureAccess;
    }

    private PreviewSampleLocation? SampleLocation( Point2 point, PreviewCaptureTarget target )
    {
        if ( _screen is not { } screen || screen.Id != target.DisplayId || !_overlay.IsVisible )
        {
            return null;
        }

        // Avalonia.Native's PointToScreen and screen bounds both use top-left desktop points, independent of Retina backing scale.
        var origin = _canvas.PointToScreen( default );
        var x = ( float ) ((origin.X - screen.Bounds.X) / screen.LayoutScale + point.X);
        var y = ( float ) ((origin.Y - screen.Bounds.Y) / screen.LayoutScale + point.Y);
        var size = new Size2( ( float ) screen.LogicalSize.Width, ( float ) screen.LogicalSize.Height );
        if ( x < 0 || y < 0 || x > size.Width || y > size.Height )
        {
            return null;
        }

        return new( new( x, y ), size );
    }
}
