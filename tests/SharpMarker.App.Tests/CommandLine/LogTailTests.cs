using System.Threading.Channels;
using SharpMarker.App;

namespace SharpMarker.App.Tests;

public sealed class LogTailTests
{
    [Fact]
    public async Task FollowPrintsAppendsAndContinuesAfterTheLogRotates( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-tail-" );
        try
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            stop.CancelAfter( TimeSpan.FromSeconds( 5 ) );

            var path = Path.Combine( root.FullName, "wayscriber.log" );
            File.WriteAllText( path, "existing\n" );
            using var output = new Lines( );
            var following = LogTail.ReadAsync( path, 1, true, output, TimeProvider.System, stop.Token );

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

    private sealed class Lines : StringWriter
    {
        private readonly Channel<string> _lines = Channel.CreateUnbounded<string>( );

        public override void WriteLine( string? value ) => _lines.Writer.TryWrite( value! );

        internal ValueTask<string> ReadAsync( CancellationToken stop ) => _lines.Reader.ReadAsync( stop );
    }
}
