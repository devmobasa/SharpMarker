using System.Threading.Channels;
using SharpMarker.App;
using SharpMarker.Config.Storage;

namespace SharpMarker.App.Tests;

public sealed class LogTailTests
{
    [Fact]
    public async Task FollowPrintsTheFirstLineOnTheNextPollAfterAReplacementOpenFails( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-tail-" );
        try
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            stop.CancelAfter( TimeSpan.FromSeconds( 5 ) );
            using var output = new Lines( );
            var path = Path.Combine( root.FullName, "wayscriber.log" );
            File.WriteAllText( path, "existing\n" );
            var failedOpen = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            var opens = 0;
            var failedAt = 0;
            var openedAt = 0;

            StreamReader Open( string target )
            {
                opens++;
                if ( opens == 2 )
                {
                    failedAt = output.FlushCount;
                    File.Move( target, target + ".raced" );
                    File.WriteAllText( target, "replacement first line\nreplacement second line\n" );
                    failedOpen.SetResult( );

                    throw new IOException( "The guarded open rejected the replacement." );
                }

                openedAt = output.FlushCount;

                return new( new FileStream( NativeFiles.OpenRegular( target ), FileAccess.Read ) );
            }

            var following = LogTail.ReadAsync( path, 1, true, output, TimeProvider.System, stop.Token, Open );
            try
            {
                Assert.Equal( "existing", await output.ReadAsync( stop.Token ) );
                File.Move( path, path + ".1" );
                File.WriteAllText( path, "superseded replacement\n" );
                await failedOpen.Task.WaitAsync( stop.Token );

                Assert.Equal( "replacement first line", await output.ReadAsync( stop.Token ) );
                Assert.Equal( "replacement second line", await output.ReadAsync( stop.Token ) );
                Assert.Equal( 3, opens );
                Assert.Equal( failedAt + 1, openedAt );
            }
            finally
            {
                stop.Cancel( );
                await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => following );
            }
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task FollowPrintsAppendsAndContinuesAfterTheLogRotates( bool throughLink )
    {
        var root = Directory.CreateTempSubdirectory( "sm-tail-" );
        try
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            stop.CancelAfter( TimeSpan.FromSeconds( 5 ) );

            var path = Path.Combine( root.FullName, "wayscriber.log" );
            File.WriteAllText( path, "existing\n" );
            var tailPath = path;
            if ( throughLink )
            {
                tailPath = Path.Combine( root.FullName, "current.log" );
                File.CreateSymbolicLink( tailPath, Path.GetFileName( path ) );
            }

            using var output = new Lines( );
            var following = LogTail.ReadAsync( tailPath, 1, true, output, TimeProvider.System, stop.Token );

            Assert.Equal( "existing", await output.ReadAsync( stop.Token ) );
            File.AppendAllText( path, "append\n" );
            Assert.Equal( "append", await output.ReadAsync( stop.Token ) );
            File.Move( path, path + ".1" );
            File.WriteAllText( path, "rotated\n" );
            Assert.Equal( "rotated", await output.ReadAsync( stop.Token ) );
            stop.Cancel( );
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => following );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    [Fact]
    public async Task FollowResolvesTheDirectoryLinkBeforeTheParentSegmentAndWaitsThroughRotation( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-tail-" );
        try
        {
            var profile = Directory.CreateDirectory( Path.Combine( root.FullName, "profile" ) ).FullName;
            var logs = Path.Combine( root.FullName, "logs" );
            var archive = Directory.CreateDirectory( Path.Combine( logs, "archive" ) ).FullName;
            var path = Path.Combine( logs, "app.log" );
            var tailPath = Path.Combine( profile, "current.log" );

            File.WriteAllText( path, "existing\n" );
            File.WriteAllText( Path.Combine( profile, "app.log" ), "wrong file\n" );
            Directory.CreateSymbolicLink( Path.Combine( profile, "hop" ), archive );
            File.CreateSymbolicLink( tailPath, Path.Combine( "hop", "..", "app.log" ) );

            using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            stop.CancelAfter( TimeSpan.FromSeconds( 5 ) );
            using var output = new Lines( );
            var following = LogTail.ReadAsync( tailPath, 1, true, output, TimeProvider.System, stop.Token );

            try
            {
                Assert.Equal( "existing", await output.ReadAsync( stop.Token ) );
                File.Move( path, path + ".1" );
                await output.WaitForFollowCheckAsync( stop.Token );
                File.WriteAllText( path, "rotated\n" );
                Assert.Equal( "rotated", await output.ReadAsync( stop.Token ) );
            }
            finally
            {
                stop.Cancel( );
                await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => following );
            }
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    private sealed class Lines : StringWriter
    {
        private readonly Channel<string> _lines = Channel.CreateUnbounded<string>( );

        private readonly Channel<bool> _flushes = Channel.CreateBounded<bool>( 1 );

        internal int FlushCount { get; private set; }

        public override void WriteLine( string? value ) => _lines.Writer.TryWrite( value! );

        public override void Flush( )
        {
            FlushCount++;
            _flushes.Writer.TryWrite( true );
        }

        internal ValueTask<string> ReadAsync( CancellationToken stop ) => _lines.Reader.ReadAsync( stop );

        internal async Task WaitForFollowCheckAsync( CancellationToken stop )
        {
            // The follow loop flushes before checking the path. Two fresh flushes bracket a check.
            _flushes.Reader.TryRead( out _ );
            await _flushes.Reader.ReadAsync( stop );
            await _flushes.Reader.ReadAsync( stop );
        }
    }
}
