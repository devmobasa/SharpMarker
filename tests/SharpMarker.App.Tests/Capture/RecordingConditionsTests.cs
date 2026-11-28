using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Recording;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class RecordingConditionsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-recording-condition" ).FullName;

    [Fact]
    public void AnUnfinishedRecordingHasNoHiddenOwnerDeadline( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        daemon.Controller.RecordingFound( new( "take", 1, null, TimeSpan.Zero, 1 ) );
        var participants = ( IOwnerParticipant[] ) daemon.Field( "_participants" )!;
        var capture = Assert.Single( participants.OfType<CaptureCoordinator>( ) );

        Assert.Null( (( IOwnerParticipant ) capture).NextDelay( ) );
    }

    [Fact]
    public void AFailedRefreshStillWakesTheOwnerWithACompletion( )
    {
        var app = new InteractionController( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ) );
        app.RecordingFound( new( "take", 1, null, TimeSpan.Zero, 1 ) );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var recorder = new ScreenRecording( _root, new ProcessRunner( ), find: _ => throw new IOException( "Unavailable" ) );
        var conditions = new RecordingConditions( recorder, app, queue, NullLogger.Instance );

        conditions.Refresh( );
        queue.Wait( TimeSpan.FromSeconds( 2 ) );

        var results = new List<OwnerResult>( );
        queue.Drain( results.Add );
        var completed = Assert.IsType<RecordingRefreshed>( Assert.Single( results ) );
        Assert.Null( completed.Found );
        Assert.True( completed.Revision > 0 );
    }

    [Fact]
    public async Task AKeptTakeIsOfferedAndASuccessfulDiscardClearsIt( )
    {
        var folder = Directory.CreateDirectory( Path.Combine( _root, "one" ) ).FullName;
        File.WriteAllText( Path.Combine( folder, "take.mkv" ), "video" );
        var recorder = new ScreenRecording( _root, new ProcessRunner( ) );
        var shown = recorder.InspectUnfinished( )!;
        var app = new InteractionController( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ) );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var conditions = new RecordingConditions( recorder, app, queue, NullLogger.Instance );

        conditions.Discover( );
        await conditions.Work.WaitAsync( TestContext.Current.CancellationToken );
        var found = Take<RecordingFound>( queue );
        conditions.Accept( found );

        Assert.Equal( shown, found.Facts );
        Assert.True( app.State.UnfinishedRecording );

        await conditions.DiscardAsync( shown.Condition );
        conditions.Accept( Take<RecordingDiscoveryRequested>( queue ) );

        // An opening can supersede discovery without losing the completed deletion's notice.
        conditions.Refresh( );
        await conditions.Work.WaitAsync( TestContext.Current.CancellationToken );
        var removed = Take<RecordingFound>( queue );
        conditions.Accept( removed );
        await conditions.Work.WaitAsync( TestContext.Current.CancellationToken );
        queue.Drain( result => conditions.Accept( Assert.IsAssignableFrom<RecordingSignal>( result ) ) );

        Assert.Null( removed.Facts );
        Assert.False( app.State.UnfinishedRecording );
        Assert.Equal( "Recording deleted", app.State.Notices.Text );
        Assert.False( Directory.Exists( folder ) );
    }

    private static T Take<T>( OwnerCompletionQueue<OwnerResult> queue ) where T : OwnerResult
    {
        var results = new List<OwnerResult>( );
        queue.Drain( results.Add );

        return Assert.IsType<T>( Assert.Single( results ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
