using System.Collections.Immutable;
using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Operations;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Recording;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class RecordingRefreshTests
{
    [Fact]
    public void AnOlderDiscoveryCannotReplaceANewerOpeningResult( )
    {
        using var scan = new ControlledScan( );
        var discovery = scan.Discover( );
        scan.WaitForScan( );
        scan.Release( );
        var older = scan.TakeDiscovery( );
        Assert.NotNull( older.Facts );
        ShutdownWait.For( discovery, TimeSpan.FromSeconds( 10 ) );
        Assert.True( discovery.IsCompletedSuccessfully );
        File.Delete( scan.Video );
        scan.Capture.RefreshRecordingCondition( );
        scan.Daemon.Handle( older );
        scan.Daemon.Handle( scan.TakeRefresh( ) );
        scan.Daemon.Handle( older );

        Assert.False( scan.Daemon.Controller.State.UnfinishedRecording );
    }

    [Fact]
    public void DiscoveryAndOpeningsShareOneScanAndOneCoalescedSuccessor( )
    {
        using var scan = new ControlledScan( );
        var discovery = scan.Discover( );
        scan.WaitForScan( );
        for ( var opening = 0; opening < 20; opening++ )
        {
            scan.Capture.RefreshRecordingCondition( );
        }

        scan.Release( );
        ShutdownWait.For( discovery, TimeSpan.FromSeconds( 10 ) );
        Assert.True( discovery.IsCompletedSuccessfully );
        scan.DrainScans( );

        Assert.Equal( 1, scan.MaximumConcurrent );
        Assert.Equal( 2, scan.Calls );
    }

    [Fact]
    public void WaitingForARefreshDispatchesUnrelatedOwnerMessages( )
    {
        using var scan = new ControlledScan( );
        scan.Capture.RefreshRecordingCondition( );
        scan.WaitForScan( );
        scan.PostFonts( );
        scan.Release( );
        scan.Daemon.Handle( scan.TakeRefresh( ) );

        Assert.True( scan.Daemon.Controller.State.UnfinishedRecording );
    }

    [Fact]
    public void ShutdownWaitsForTheActiveRecordingScanAndRejectsItsLateResult( )
    {
        using var scan = new ControlledScan( );
        scan.Capture.RefreshRecordingCondition( );
        scan.WaitForScan( );
        scan.Capture.RefreshRecordingCondition( );
        var shutdown = scan.Capture.EndRecordingForShutdownAsync( );

        Assert.False( shutdown.IsCompleted );
        scan.Release( );
        ShutdownWait.For( shutdown, TimeSpan.FromSeconds( 10 ) );
        scan.DrainScans( );

        Assert.Equal( 1, scan.Calls );
        Assert.False( scan.Daemon.Controller.State.UnfinishedRecording );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AScanFromBeforeDiscoveryCannotRestoreARecoveredOrDiscardedTake( bool discard )
    {
        using var scan = new ControlledScan( );
        scan.Capture.RefreshRecordingCondition( );
        scan.WaitForScan( );
        scan.Release( );
        var pending = scan.TakeRefresh( );
        scan.DiscoverOnOwner( );
        scan.Daemon.Handle( pending );
        scan.Daemon.Handle( scan.TakeDiscovery( ) );
        if ( discard )
        {
            scan.Daemon.Dispatch( new DiscardScreenRecording( ) { Condition = scan.Facts.Condition } );
        }
        else
        {
            // The take vanishes before Recover runs, so the real coordinator observes no kept take.
            File.Delete( scan.Video );
            var request = Assert.Single( scan.Daemon.Controller.Execute( CommandNames.RecoverRecording ).Effects.OfType<FinishScreenRecording>( ) );
            scan.Daemon.Dispatch( request );
        }

        scan.Daemon.DrainUntil( ( ) => !scan.Daemon.Controller.State.UnfinishedRecording &&
            !scan.Daemon.Controller.State.Operations.IsBusy( OperationSlot.RecordingFinish ) );
        scan.Daemon.Handle( pending );

        Assert.False( scan.Daemon.Controller.State.UnfinishedRecording );
    }

    [Fact]
    public void ANewOpeningInvalidatesAnOlderSnapshotEvenWhenTheConditionWasUnchanged( )
    {
        using var scan = new ControlledScan( );
        scan.Capture.RefreshRecordingCondition( );
        scan.WaitForScan( );
        scan.Release( );
        var older = scan.TakeRefresh( );
        File.Delete( scan.Video );
        scan.Capture.RefreshRecordingCondition( );
        // Retire the old flight so a coalesced successor can run, then replay its late delivery after the newer result.
        scan.Daemon.Handle( older );
        var newer = scan.TakeRefresh( );
        scan.Daemon.Handle( newer );
        scan.Daemon.Handle( older );

        Assert.False( scan.Daemon.Controller.State.UnfinishedRecording );
    }

    [Fact]
    public void RapidOpeningsRunOneRecordingScanAndCoalesceOneMore( )
    {
        using var scan = new ControlledScan( );
        scan.Capture.RefreshRecordingCondition( );
        scan.WaitForScan( );
        for ( var opening = 0; opening < 20; opening++ )
        {
            scan.Capture.RefreshRecordingCondition( );
        }

        scan.Release( );
        scan.DrainScans( );

        Assert.Equal( 1, scan.MaximumConcurrent );
        Assert.Equal( 2, scan.Calls );
    }

    private sealed class ControlledScan : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-refresh-" );

        private readonly ManualResetEventSlim _entered = new( );

        private readonly ManualResetEventSlim _release = new( );

        private int _active;

        private int _calls;

        private int _maximum;

        private readonly RecordingConditions _conditions;

        internal ControlledScan( )
        {
            var folder = Directory.CreateDirectory( Path.Combine( _root.FullName, "one" ) ).FullName;
            Video = Path.Combine( folder, "take.mkv" );
            File.WriteAllText( Video, "video" );
            var find = typeof( RecordingTake ).GetMethod( "Find", BindingFlags.Static | BindingFlags.NonPublic )!
                .CreateDelegate<Func<string, ImmutableArray<RecordingTake>>>( );
            var recorder = new ScreenRecording( _root.FullName, new ProcessRunner( ), find: root =>
            {
                var active = Interlocked.Increment( ref _active );
                Interlocked.Exchange( ref _maximum, Math.Max( active, _maximum ) );
                var call = Interlocked.Increment( ref _calls );
                var takes = find( root );
                if ( call == 1 )
                {
                    _entered.Set( );
                    Assert.True( _release.Wait( TimeSpan.FromSeconds( 10 ) ) );
                }

                Interlocked.Decrement( ref _active );

                return takes;
            } );
            Facts = RecordingTake.Summarize( find( _root.FullName ) )!;
            Daemon = new( );
            var startup = Daemon.Sessions.Recoveries.Work;
            Assert.True( startup.Wait( TimeSpan.FromSeconds( 10 ) ) );
            Queue.Drain( Daemon.Handle );
            Capture = Assert.Single( (( IOwnerParticipant[] ) Daemon.Field( "_participants" )!).OfType<CaptureCoordinator>( ) );
            var field = typeof( CaptureCoordinator ).GetField( "_recordingConditions", BindingFlags.NonPublic | BindingFlags.Instance )!;
            var existing = ( RecordingConditions ) field.GetValue( Capture )!;
            Assert.True( existing.Work.Wait( TimeSpan.FromSeconds( 10 ) ) );
            Queue.Drain( Daemon.Handle );
            _conditions = new RecordingConditions( recorder, Daemon.Controller, Queue, NullLogger.Instance );
            field.SetValue( Capture, _conditions );
        }

        internal DaemonControlTests.Daemon Daemon { get; }

        internal CaptureCoordinator Capture { get; }

        internal SharpMarker.Interaction.Runtime.Core.RecordingFacts Facts { get; }

        internal string Video { get; }

        internal int Calls => Volatile.Read( ref _calls );

        internal int MaximumConcurrent => Volatile.Read( ref _maximum );

        private OwnerCompletionQueue<OwnerResult> Queue => ( OwnerCompletionQueue<OwnerResult> ) Daemon.Field( "_completions" )!;

        internal Task Discover( ) => Task.Run( ( ) => _conditions.OfferKept( ) );

        internal void DiscoverOnOwner( ) => _conditions.Discover( );

        internal void PostFonts( ) => Queue.Post( new FontsFound( new( [] ) ) );

        internal void WaitForScan( ) => Daemon.DrainUntil( ( ) => _entered.IsSet );

        internal void Release( ) => _release.Set( );

        internal RecordingRefreshed TakeRefresh( ) => Take<RecordingRefreshed>( );

        internal RecordingFound TakeDiscovery( ) => Take<RecordingFound>( );

        private T Take<T>( ) where T : OwnerResult
        {
            var results = new List<T>( );
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
            while ( results.Count == 0 && DateTime.UtcNow < deadline )
            {
                Queue.Wait( TimeSpan.FromMilliseconds( 20 ) );
                Queue.Drain( result =>
                {
                    if ( result is T found )
                    {
                        results.Add( found );
                    }
                    else
                    {
                        Daemon.Handle( result );
                    }
                } );
            }

            return Assert.Single( results );
        }

        internal void DrainScans( )
        {
            Task previous;
            do
            {
                previous = _conditions.Work;
                Assert.True( previous.Wait( TimeSpan.FromSeconds( 10 ) ) );
                Queue.Drain( Daemon.Handle );
            }
            while ( !ReferenceEquals( previous, _conditions.Work ) );
        }

        public void Dispose( )
        {
            _release.Set( );
            DrainScans( );
            Daemon.Dispose( );
            _entered.Dispose( );
            _release.Dispose( );
            _root.Delete( true );
        }
    }
}
