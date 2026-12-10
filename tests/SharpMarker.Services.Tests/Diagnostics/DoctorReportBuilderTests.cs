using SharpMarker.Services.Diagnostics;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class DoctorReportBuilderTests
{
    private const int DeadlineMilliseconds = 3_600_000;

    private const int SilentProbeTimerCount = 4;

    private static readonly TimeSpan Generous = TimeSpan.FromSeconds( 30 );

    [Fact]
    public async Task TheReportCarriesEveryProbesAnswerAndTheBuildItWasGiven( )
    {
        var sample = DoctorSamples.Report( ) with { Generated = DateTimeOffset.UnixEpoch };
        var time = new ManualTimeProvider( timestamp: 0, utcNow: DateTimeOffset.UnixEpoch, timers: ManualTimeProvider.TimerScheduling.Manual );

        var report = await DoctorReportBuilder.BuildAsync( sample.Build, Answering( sample ), time, Generous,
            TestContext.Current.CancellationToken );

        Assert.Equal( DoctorSamples.Text( sample ), DoctorSamples.Text( report ) );
    }

    [Fact]
    public async Task AllQuestionsAreAskedAtOnce( )
    {
        var time = new ManualTimeProvider( timestamp: 0, utcNow: DateTimeOffset.UnixEpoch, timers: ManualTimeProvider.TimerScheduling.Manual );
        var sample = DoctorSamples.Report( ) with { Generated = DateTimeOffset.UnixEpoch };
        var started = 0;
        var all = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var expected = 10 + sample.Tools.Length;

        // Each probe answers only once every probe has started, so a sequential builder cannot finish.
        async Task<T> Together<T>( T answer )
        {
            if ( Interlocked.Increment( ref started ) == expected )
            {
                all.SetResult( );
            }

            await all.Task.WaitAsync( TestContext.Current.CancellationToken );

            return answer;
        }

        var probes = new DoctorProbes( _ => Together( sample.Desktop ), _ => Together( sample.Wayland ), _ => Together( sample.Portals ),
            [.. sample.Tools.Select( tool => new DoctorToolProbe( tool.Name, tool.Features, _ => Together( tool ) ) )],
            _ => Together( sample.Background.Tray ), _ => Together( sample.Background.Daemon ), _ => Together( sample.Background.Service ),
            _ => Together( sample.HyprlandKeys ), _ => Together( sample.Paths ), _ => Together( sample.Language ) )
        {
            CommandsReceived = _ => Together( sample.CommandsReceived )
        };

        var work = DoctorReportBuilder.BuildAsync( sample.Build, probes, time, Generous, TestContext.Current.CancellationToken );
        var report = await work.WaitAsync( Generous, TestContext.Current.CancellationToken );

        Assert.Equal( expected, started );
        Assert.Equal( DoctorSamples.Text( sample ), DoctorSamples.Text( report ) );
    }

    [Fact]
    public async Task AQuestionThatNeverAnswersIsReportedAsTimedOutAndTheRestStillArrive( )
    {
        var sample = DoctorSamples.Report( );
        var time = new ManualTimeProvider( timestamp: 0, utcNow: DateTimeOffset.UnixEpoch, timers: ManualTimeProvider.TimerScheduling.Manual );
        var waylandStarted = new TaskCompletionSource<CancellationToken>( TaskCreationOptions.RunContinuationsAsynchronously );
        var toolStarted = new TaskCompletionSource<CancellationToken>( TaskCreationOptions.RunContinuationsAsynchronously );

        var silentTool = new DoctorToolProbe( "tesseract", [DoctorFeature.CopyTextFromScreen], stop => Never<DoctorTool>( stop, toolStarted ) );
        var probes = Answering( sample ) with
        {
            Wayland = stop => Never<DoctorWayland>( stop, waylandStarted ),
            Tools = [silentTool]
        };

        var work = DoctorReportBuilder.BuildAsync( sample.Build, probes, time, TimeSpan.FromMilliseconds( DeadlineMilliseconds ),
            TestContext.Current.CancellationToken );

        var waylandStop = await waylandStarted.Task.WaitAsync( Generous, TestContext.Current.CancellationToken );
        var toolStop = await toolStarted.Task.WaitAsync( Generous, TestContext.Current.CancellationToken );

        // Each silent probe keeps a cancellation timer and a WaitAsync timer armed.
        var stop = TestContext.Current.CancellationToken;
        var settled = SpinWait.SpinUntil( ( ) => IsStoppedOrOnlySilentProbesArmed( stop, time ), Generous );
        stop.ThrowIfCancellationRequested( );

        Assert.True( settled, "Only the silent probes should still have armed timers." );

        Assert.False( work.IsCompleted );
        Assert.False( waylandStop.IsCancellationRequested );
        Assert.False( toolStop.IsCancellationRequested );

        time.Advance( TimeSpan.FromMilliseconds( DeadlineMilliseconds + 1 ) );
        Assert.True( waylandStop.IsCancellationRequested );
        Assert.True( toolStop.IsCancellationRequested );
        var report = await work.WaitAsync( Generous, TestContext.Current.CancellationToken );

        Assert.Equal( (DoctorReach.Failed, new TimeoutException( ).Message), (report.Wayland.Reach, report.Wayland.Detail) );
        Assert.Empty( report.Wayland.Protocols );
        var tool = Assert.Single( report.Tools );
        Assert.Equal( ("tesseract", DoctorToolState.Failed), (tool.Name, tool.State) );
        Assert.Equal( new TimeoutException( ).Message, tool.Detail );
        Assert.Equal( sample.Portals, report.Portals );
        Assert.Equal( sample.Language, report.Language );
    }

    [Fact]
    public async Task CancellingTheReportStillReachesTheCaller( )
    {
        var sample = DoctorSamples.Report( );
        var time = new ManualTimeProvider( timestamp: 0, utcNow: DateTimeOffset.UnixEpoch, timers: ManualTimeProvider.TimerScheduling.Manual );
        var started = new TaskCompletionSource<CancellationToken>( TaskCreationOptions.RunContinuationsAsynchronously );
        var probes = Answering( sample ) with { Wayland = token => Never<DoctorWayland>( token, started ) };
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var work = DoctorReportBuilder.BuildAsync( sample.Build, probes, time, Generous, stop.Token );
        await started.Task.WaitAsync( Generous, TestContext.Current.CancellationToken );

        stop.Cancel( );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => work.WaitAsync( Generous, TestContext.Current.CancellationToken ) );
    }

    [Fact]
    public async Task AQuestionThatThrowsReportsItsReason( )
    {
        var sample = DoctorSamples.Report( );
        var probes = Answering( sample ) with { Portals = static _ => Task.FromException<DoctorPortals>( new IOException( "bus closed" ) ) };
        var time = new ManualTimeProvider( timestamp: 0, utcNow: DateTimeOffset.UnixEpoch, timers: ManualTimeProvider.TimerScheduling.Manual );

        var report = await DoctorReportBuilder.BuildAsync( sample.Build, probes, time, Generous,
            TestContext.Current.CancellationToken );

        Assert.Equal( (DoctorReach.Failed, "bus closed"), (report.Portals.Reach, report.Portals.Detail) );
        Assert.Empty( report.Portals.Interfaces );
    }

    private static bool IsStoppedOrOnlySilentProbesArmed( CancellationToken stop, ManualTimeProvider time )
    {
        return stop.IsCancellationRequested || time.ArmedTimers( ).Count == SilentProbeTimerCount;
    }

    [Fact]
    public async Task CaptureEnvironmentReadsDesktopWaylandAndPortals( )
    {
        var sample = DoctorSamples.Report( );
        var probes = Answering( sample );
        var time = new ManualTimeProvider( );

        var capture = await DoctorReportBuilder.ReadCaptureEnvironmentAsync( probes.Desktop, probes.Wayland, probes.Portals, time, Generous,
            TestContext.Current.CancellationToken );

        Assert.Equal( (sample.Desktop, sample.Wayland, sample.Portals), capture );
    }

    private static DoctorProbes Answering( DoctorReport sample )
    {
        return new(
            _ => Task.FromResult( sample.Desktop ), _ => Task.FromResult( sample.Wayland ), _ => Task.FromResult( sample.Portals ),
            [.. sample.Tools.Select( tool => new DoctorToolProbe( tool.Name, tool.Features, _ => Task.FromResult( tool ) ) )],
            _ => Task.FromResult( sample.Background.Tray ), _ => Task.FromResult( sample.Background.Daemon ),
            _ => Task.FromResult( sample.Background.Service ), _ => Task.FromResult( sample.HyprlandKeys ),
            _ => Task.FromResult( sample.Paths ), _ => Task.FromResult( sample.Language ) );
    }

    private static Task<T> Never<T>( CancellationToken stop, TaskCompletionSource<CancellationToken> started )
    {
        var pending = new TaskCompletionSource<T>( TaskCreationOptions.RunContinuationsAsynchronously );
        started.SetResult( stop );

        return pending.Task;
    }
}
