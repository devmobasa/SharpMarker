using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class FrameMetricsTextTests
{
    /// <summary>A capture hides the controls and shows them again without a new frame; the text must not keep the frame from before.</summary>
    [AvaloniaFact]
    public void MetricsComposedWhileACaptureHidesTheControlsShowOnceTheControlsReturn( )
    {
        using var metrics = new FrameMetricsText( );
        var controls = new Window { Content = metrics.Block };
        controls.Show( );
        metrics.Observe( Frame( copied: 1 ) );
        metrics.Refresh( );

        controls.Hide( );
        metrics.Observe( Frame( copied: 2 ) );
        controls.Show( );

        Assert.Equal( Frame( copied: 2 ).Describe( ), metrics.Block.Text );
        controls.Close( );
    }

    private static PreviewFrameMetrics Frame( long copied ) => new( 1920, 1080, 1, null, copied, TimeSpan.Zero, TimeSpan.Zero, 0, 0 );
}
