using System.Diagnostics;
using System.Globalization;
using SharpMarker.Services.Recording;

namespace SharpMarker.Services.Tests;

public sealed partial class ScreenRecordingTests
{
    private readonly List<ScreenRecording> _recordings = [];

    private readonly List<IDisposable> _tools = [];

    private readonly List<Task> _starts = [];

    private readonly List<Task<string>> _answers = [];

    private readonly CancellationTokenSource _lifetime = new( );

    private string ChildIds => Path.Combine( _folder, "children" );

    public ValueTask InitializeAsync( ) => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync( )
    {
        try
        {
            await _lifetime.CancelAsync( );

            try
            {
                await Task.WhenAll( _starts );
            }
            finally
            {
                foreach ( var recording in _recordings )
                {
                    await recording.AbandonAsync( );
                }

                try
                {
                    await Task.WhenAll( _answers );
                }
                catch ( OperationCanceledException ) when ( _lifetime.IsCancellationRequested )
                {
                    // A failed test may leave a responder waiting for a request that will never arrive.
                }

                _lifetime.Dispose( );
                AssertChildrenExited( );
            }
        }
        finally
        {
            try
            {
                foreach ( var tool in _tools )
                {
                    tool.Dispose( );
                }
            }
            finally
            {
                Directory.Delete( _folder, recursive: true );
            }
        }
    }

    private Task<WorkerNotice?> StartAsync( ScreenRecording recording, bool remember, Action ended, CancellationToken stop )
    {
        var starting = StartOwnedAsync( recording, remember, ended, stop );
        _starts.Add( starting );

        return starting;
    }

    private async Task<WorkerNotice?> StartOwnedAsync( ScreenRecording recording, bool remember, Action ended, CancellationToken stop )
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource( stop, _lifetime.Token );

        return await recording.StartAsync( remember, ended, linked.Token );
    }

    private void AssertChildrenExited( )
    {
        if ( !File.Exists( ChildIds ) )
        {
            return;
        }

        foreach ( var line in File.ReadAllLines( ChildIds ) )
        {
            var id = int.Parse( line, CultureInfo.InvariantCulture );
            Process child;
            try
            {
                child = Process.GetProcessById( id );
            }
            catch ( ArgumentException )
            {
                // Reaped children no longer have a process entry.
                continue;
            }

            using ( child )
            {
                Assert.True( child.HasExited, $"Recorder child {id} survived fixture cleanup." );
            }
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task TeardownEndsAnOwnedRecorderAfterATestStageFails( )
    {
        var fixture = new ScreenRecordingTests( );
        var failure = new InvalidOperationException( "test stage failed" );
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>( async ( ) =>
        {
            await using ( fixture )
            {
                var recording = fixture.Recorder( fixture.Script( StandIn ) );
                Assert.Null( await fixture.StartAsync( recording, false, ( ) => { }, TestContext.Current.CancellationToken ) );
                _ = fixture.AnswerStop( );

                throw failure;
            }
        } );

        Assert.Same( failure, thrown );
        Assert.False( Directory.Exists( fixture._folder ) );
    }
}
