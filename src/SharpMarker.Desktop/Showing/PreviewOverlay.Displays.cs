using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewOverlay
{
    internal static string? DisplayLabel( PreviewDisplay? screen ) =>
        screen?.OutputName is { } output && !string.Equals( output, screen.Name, StringComparison.OrdinalIgnoreCase )
            ? $"{screen.Name} ({output})"
            : screen?.Name;

    internal void PreferDisplay( string? preferredOutput )
    {
        if ( _displaySelection.Prefer( preferredOutput ) )
        {
            RefreshDisplays( resetSelection: true );
        }
    }

    internal MonitorDiscovery ReadMonitorDiscovery( ) => _displaySelection.ReadMonitorDiscovery( );

    internal void SelectDisplay( nint id )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        if ( _displaySelection.Choose( id, out var displays ) is not { } selected )
        {
            return;
        }

        if ( selected == _screen )
        {
            _displaySelection.Apply( displays, selected );

            return;
        }

        var visible = _window.IsVisible;
        var drawing = _canvas.Drawing || AwaitingDrawing;
        HideOverlay( displayChanged: true );
        _displayCaptureRevision++;
        _screen = selected;
        _displays.SelectedItem = selected;
        _displaySelection.Apply( displays, selected );
        if ( visible )
        {
            ShowOverlay( drawing );
        }

        MonitorDiscoveryChanged?.Invoke( this, EventArgs.Empty );
    }

    internal void RefreshDisplays( ) => RefreshDisplays( resetSelection: false );

    internal void OnScreensChanged( )
    {
        _displayCaptureRevision++;
        RefreshDisplays( );
        MonitorDiscoveryChanged?.Invoke( this, EventArgs.Empty );
    }

    internal PreviewDisplayCaptureTarget? ReadDisplayCaptureTarget( )
    {
        if ( _gate.Quitting || !_lifecycle.CanShow || _screen is not { } selected )
        {
            return null;
        }

        return _platform.Displays.Read( ).Any( selected.HasSameGeometry ) ? new( selected, _displayCaptureRevision ) : null;
    }

    internal bool IsDisplayRegionVisible( ) => !_platform.Windowed && _window.IsVisible && _lifecycle.CanShow;

    internal bool IsDisplayRegionAligned( PreviewDisplayCaptureTarget target ) =>
        !_platform.Windowed && _platform.Displays.IsValid( _window, target.Display, windowed: false );

    internal PreviewCaptureTarget? CaptureTarget( )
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

    internal PreviewSampleLocation? SampleLocation( Point2 point, PreviewCaptureTarget target )
    {
        if ( _screen is not { } screen || screen.Id != target.DisplayId || !_window.IsVisible )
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

    private void RememberCaptureWindow( )
    {
        try
        {
            _session.ScreenCapture?.RememberActiveWindow( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            _session.Links.Failures.Report( PreviewFailureNames.CaptureWindow, error );
        }
    }

    internal bool TryPlaceShowingWindow( long generation )
    {
        if ( _screen is not { } screen )
        {
            return false;
        }

        _platform.Displays.Place( _window, screen, _platform.Windowed );

        return _readiness.IsCurrentShowing( generation ) && _platform.Displays.IsValid( _window, screen, _platform.Windowed );
    }

    internal bool HasCurrentFrameGeometry( PreviewFrame frame )
    {
        var displays = _platform.Displays.ReadPlacement( );
        var current = displays.FirstOrDefault( display => display.Id == _screen?.Id );
        if ( _screen is not { } selected || current is null || !selected.HasSameGeometry( current ) )
        {
            return false;
        }

        if ( frame.Size != _canvas.Bounds.Size || frame.Scale != _window.RenderScaling )
        {
            return false;
        }

        return _platform.Displays.IsValid( _window, current, _platform.Windowed );
    }

    private void ConfigureDisplayChoices( )
    {
        _displays.SelectionChanged += ( _, _ ) =>
        {
            if ( !_refreshingDisplays && _displays.SelectedItem is PreviewDisplay screen )
            {
                SelectDisplay( screen.Id );
            }
        };
        _displays.ItemTemplate = new FuncDataTemplate<PreviewDisplay>( ( screen, _ ) => new TextBlock
        {
            Text = $"{DisplayLabel( screen )} — {screen?.Bounds.Width}×{screen?.Bounds.Height} @{screen?.BackingScale:0.##}"
        } );
    }

    private void RefreshDisplays( bool resetSelection )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        var (displays, selected, topologyChanged) = _displaySelection.Refresh( _screen, resetSelection );
        var selectionChanged = selected != _screen;
        if ( PreviewDisplaySelection.IsSelectedDisplayChanged( _screen, selected ) )
        {
            _displayCaptureRevision++;
            if ( !resetSelection || _window.IsVisible || _suppression.Acquiring || _placingOverlay )
            {
                HideOverlay( displayChanged: true );
            }

            _status.Set( "Selected display changed. Choose Draw to use its current geometry." );
        }

        _screen = selected;
        _displaySelection.Apply( displays, selected );
        _refreshingDisplays = true;
        try
        {
            _displays.ItemsSource = displays;
            _displays.SelectedItem = selected;
        }
        finally
        {
            _refreshingDisplays = false;
        }

        if ( selectionChanged || topologyChanged )
        {
            MonitorDiscoveryChanged?.Invoke( this, EventArgs.Empty );
        }
    }

    private void OverlayGeometryChanged( )
    {
        _canvas.RequestFrame( );
        if ( _placingOverlay || _gate.Quitting || !_window.IsVisible )
        {
            return;
        }

        if ( !AwaitingDrawing )
        {
            if ( _platform.Windowed )
            {
                if ( _canvas.Drawing )
                {
                    BeginDrawingReadiness( );
                }
            }
            else if ( _screen is not { } screen || !_platform.Displays.IsValid( _window, screen, _platform.Windowed ) )
            {
                HideOverlay( );
            }

            return;
        }

        BeginDrawingReadiness( defer: true );
    }
}
