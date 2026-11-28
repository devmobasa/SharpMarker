using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal sealed class FrameMetricsText : IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds( 250 );

    private PreviewFrameMetrics? _latest;

    private IDisposable? _refresh;

    private bool _disposed;

    private Window? _window;

    internal FrameMetricsText( ) => Block.AttachedToVisualTree += ( _, _ ) => Watch( TopLevel.GetTopLevel( Block ) as Window );

    internal TextBlock Block { get; } = new( ) { TextWrapping = TextWrapping.Wrap };

    private bool Showing => !_disposed && Block.IsEffectivelyVisible &&
                            TopLevel.GetTopLevel( Block ) is Window { IsVisible: true, WindowState: not WindowState.Minimized };

    internal void Observe( PreviewFrameMetrics metrics )
    {
        _latest = metrics;
        if ( Showing )
        {
            _refresh ??= DispatcherTimer.RunOnce( Refresh, RefreshInterval );
        }
    }

    internal string DescribeLastFrame( ) => _latest?.Describe( ) ?? "No frame composed yet";

    internal void Refresh( )
    {
        CancelRefresh( );
        if ( Showing )
        {
            Block.Text = _latest?.Describe( );
        }
    }

    /// <summary>
    /// A restore from the taskbar, or a capture that hides and then shows the controls, does not pass through the panel's own show, so the
    /// text catches up when the window's state or visibility changes.
    /// </summary>
    private void Watch( Window? window )
    {
        if ( window is null || ReferenceEquals( window, _window ) )
        {
            return;
        }

        _window = window;
        window.PropertyChanged += ( _, change ) =>
        {
            if ( change.Property == Window.WindowStateProperty || change.Property == Visual.IsVisibleProperty )
            {
                Refresh( );
            }
        };
    }

    public void Dispose( )
    {
        _disposed = true;
        CancelRefresh( );
    }

    private void CancelRefresh( )
    {
        _refresh?.Dispose( );
        _refresh = null;
    }
}
