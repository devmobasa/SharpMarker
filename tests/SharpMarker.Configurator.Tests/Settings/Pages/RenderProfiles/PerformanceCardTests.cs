using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

public sealed class PerformanceCardTests
{
    [AvaloniaFact]
    public async Task PollingStartsOnlyForAVisibleCardAndDetachingCancelsAnOutstandingRead( )
    {
        var started = new TaskCompletionSource<CancellationToken>( TaskCreationOptions.RunContinuationsAsynchronously );
        var pending = new TaskCompletionSource<FramePerformance>( TaskCreationOptions.RunContinuationsAsynchronously );
        var reads = 0;

        Task<FramePerformance> Read( CancellationToken stop )
        {
            reads++;
            started.TrySetResult( stop );

            return pending.Task.WaitAsync( stop );
        }

        var report = DiagnosticsSamples.Report( ) with { Performance = new( [new( 0, 2, 3, 4 )], 16.67, 100, 80 ) };
        var page = new DiagnosticsPage( ConfiguratorText.English, _ => Task.FromResult<DoctorReport?>( report ), performance: Read );
        var scroll = new ScrollViewer { Content = page.View };
        var window = new Window { Width = 960, Height = 1400, Content = scroll };
        window.Show( );
        window.UpdateLayout( );
        try
        {
            await Until( ( ) => AboutWindowTests.Find<Button>( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled );
            scroll.Offset = new( 0, 100_000 );
            window.UpdateLayout( );
            await PumpFor( 1200 );
            Assert.Equal( 0, reads );

            AboutWindowTests.Find<Control>( window, DiagnosticsNames.PerformanceGraph ).BringIntoView( );
            window.UpdateLayout( );
            await Until( ( ) => started.Task.IsCompleted );
            Assert.Equal( 1, reads );
            scroll.Content = null;
            Assert.True( (await started.Task).IsCancellationRequested );
            await PumpFor( 1200 );
            Assert.Equal( 1, reads );
        }
        finally
        {
            window.Close( );
        }
    }

    private static async Task Until( Func<bool> ready )
    {
        for ( var attempt = 0; attempt < 200 && !ready( ); attempt++ )
        {
            Dispatcher.UIThread.RunJobs( );
            await Task.Delay( 20, TestContext.Current.CancellationToken );
        }

        Assert.True( ready( ) );
    }

    private static async Task PumpFor( int milliseconds )
    {
        var until = DateTime.UtcNow.AddMilliseconds( milliseconds );
        while ( DateTime.UtcNow < until )
        {
            Dispatcher.UIThread.RunJobs( );
            await Task.Delay( 20, TestContext.Current.CancellationToken );
        }
    }
}
