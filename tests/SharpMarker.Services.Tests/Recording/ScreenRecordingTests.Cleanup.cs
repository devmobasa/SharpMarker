using System.Globalization;

namespace SharpMarker.Services.Tests;

public sealed partial class ScreenRecordingTests
{
    [Fact]
    public async Task ATeardownAssertionFailureStillRemovesTheRecordingFixturesDirectory( )
    {
        var fixture = new ScreenRecordingTests( );
        try
        {
            File.WriteAllText( fixture.ChildIds, Environment.ProcessId.ToString( CultureInfo.InvariantCulture ) );

            await Assert.ThrowsAsync<Xunit.Sdk.TrueException>( ( ) => fixture.DisposeAsync( ).AsTask( ) );

            Assert.False( Directory.Exists( fixture._folder ) );
        }
        finally
        {
            fixture._lifetime.Dispose( );
            if ( Directory.Exists( fixture._folder ) )
            {
                Directory.Delete( fixture._folder, recursive: true );
            }
        }
    }
}
