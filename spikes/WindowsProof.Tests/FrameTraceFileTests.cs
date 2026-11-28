using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof.Tests;

public sealed class FrameTraceFileTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory( "sharpmarker-frame-trace-" ).FullName;

    public void Dispose( ) => Directory.Delete( _directory, recursive: true );

    [Fact]
    public void TheFrameEventSourceBuildsItsManifest( ) => Assert.Null( PreviewFrameEvents.Log.ConstructionException );

    [Fact]
    public void EventsReachTheFileWithTheirPayloadAndTheFooterCountsNoDrops( )
    {
        var path = Path.Combine( _directory, "frames.csv" );
        var trace = FrameTraceFile.Start( path, batches: false );
        Assert.NotNull( trace );

        PreviewFrameEvents.Log.FrameStarted( 7, 1000 );
        PreviewFrameEvents.Log.FrameComposed( 7, 2000, 4096 );
        PreviewFrameEvents.Log.PointerSample( 900, 42, 3 );
        PreviewFrameEvents.Log.DrawRequested( 2, 800 );
        PreviewFrameEvents.Log.DrawInputEnabled( 2, 2100 );
        trace.Dispose( );

        var lines = File.ReadAllLines( path );
        Assert.StartsWith( "# frequency=", lines[0] );
        Assert.Equal( "# columns=event,a,b,c", lines[1] );
        Assert.Contains( "FrameStarted,7,1000,0", lines );
        Assert.Contains( "FrameComposed,7,2000,4096", lines );
        Assert.Contains( "PointerSample,900,42,3", lines );
        Assert.Contains( "DrawRequested,2,800,0", lines );
        Assert.Contains( "DrawInputEnabled,2,2100,0", lines );
        Assert.Equal( "# dropped=0", lines[^1] );
    }

    [Fact]
    public void BatchAcknowledgementsAreRecordedOnlyWhenAsked( )
    {
        var without = Path.Combine( _directory, "without.csv" );
        var plain = FrameTraceFile.Start( without, batches: false );
        Assert.NotNull( plain );
        Assert.False( PreviewFrameEvents.Log.IsTracingBatches );
        plain.Dispose( );

        var with = Path.Combine( _directory, "with.csv" );
        var batches = FrameTraceFile.Start( with, batches: true );
        Assert.NotNull( batches );
        Assert.True( PreviewFrameEvents.Log.IsTracingBatches );
        PreviewFrameEvents.Log.BatchRendered( 3, 5000 );
        batches.Dispose( );

        Assert.Contains( "BatchRendered,3,5000,0", File.ReadAllLines( with ) );
    }

    [Fact]
    public void DisposingTwiceWritesOneFooter( )
    {
        var path = Path.Combine( _directory, "twice.csv" );
        var trace = FrameTraceFile.Start( path, batches: false );
        Assert.NotNull( trace );

        trace.Dispose( );
        trace.Dispose( );

        Assert.Single( File.ReadAllLines( path ), line => line.StartsWith( "# dropped=", StringComparison.Ordinal ) );
    }

    [Fact]
    public async Task AStalledWriterLeavesTheTraceIncompleteWithoutDisposeTouchingIt( )
    {
        var stalled = new StalledWriter( );
        var trace = FrameTraceFile.Open( stalled, batches: false, TimeSpan.FromMilliseconds( 50 ) );
        PreviewFrameEvents.Log.FrameStarted( 1, 10 );
        await stalled.Entered.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        trace.Dispose( );

        Assert.False( trace.Completed );
        Assert.False( stalled.Disposed );
        stalled.Release.SetResult( );
        await WaitForAsync( ( ) => trace.Completed );
        Assert.True( stalled.Disposed );
        Assert.Equal( "# dropped=0", stalled.Lines[^1] );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AFailedWriteStillClosesTheFileAndLeavesTheTraceIncomplete( bool duringFlush )
    {
        var failing = new FailingWriter( duringFlush );
        var trace = FrameTraceFile.Open( failing, batches: false, TimeSpan.FromSeconds( 5 ) );
        PreviewFrameEvents.Log.FrameStarted( 1, 10 );

        trace.Dispose( );
        await WaitForAsync( ( ) => failing.Disposed );

        Assert.True( failing.Disposed );
        Assert.False( trace.Completed );
        var expected = duringFlush ? $"FrameStarted,1,10,0{Environment.NewLine}" : "";
        Assert.Equal( $"{expected}# failure=disk full{Environment.NewLine}", failing.ToString( ) );
    }

    [Fact]
    public void AnUnwritableFolderLeavesTheProofWithoutATrace( )
    {
        var blocked = Path.Combine( _directory, "file" );
        File.WriteAllText( blocked, "" );

        Assert.Null( FrameTraceFile.Start( Path.Combine( blocked, "frames.csv" ), batches: false ) );
    }

    private static async Task WaitForAsync( Func<bool> condition )
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 5 );
        while ( !condition( ) && DateTime.UtcNow < deadline )
        {
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }
    }

    /// <summary>Fails during a data write or flush, permits a footer, and records that it was still closed.</summary>
    private sealed class FailingWriter( bool duringFlush ) : StringWriter
    {
        internal bool Disposed { get; private set; }

        public override Task WriteLineAsync( string? value )
        {
            if ( !duringFlush && value?.StartsWith( '#' ) != true )
            {
                throw new IOException( "disk full" );
            }

            return base.WriteLineAsync( value );
        }

        public override Task FlushAsync( ) => duringFlush ? Task.FromException( new IOException( "disk full" ) ) : base.FlushAsync( );

        public override ValueTask DisposeAsync( )
        {
            Disposed = true;

            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Blocks its first line until released, as a stuck disk or pipe would.</summary>
    private sealed class StalledWriter : StringWriter
    {
        internal TaskCompletionSource Entered { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal TaskCompletionSource Release { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal List<string> Lines { get; } = [];

        internal bool Disposed { get; private set; }

        public override async Task WriteLineAsync( string? value )
        {
            Entered.TrySetResult( );
            await Release.Task;
            Lines.Add( value ?? "" );
        }

        public override ValueTask DisposeAsync( )
        {
            Disposed = true;

            return ValueTask.CompletedTask;
        }
    }
}
