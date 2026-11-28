using SharpMarker.App;

namespace SharpMarker.App.Tests;

public sealed class ImageDecodeSlotTests
{
    [Fact]
    public async Task SanitizingAndNativeDecodesNeverHoldPeakRasterMemoryTogether( )
    {
        var slot = new ImageDecodeSlot( );
        using var decodeEntered = new ManualResetEventSlim( );
        using var releaseDecode = new ManualResetEventSlim( );
        using var sanitizeEntered = new ManualResetEventSlim( );
        using var releaseSanitize = new ManualResetEventSlim( );
        var first = Task.Run( ( ) => slot.Run( TestContext.Current.CancellationToken, ( ) =>
        {
            decodeEntered.Set( );
            releaseDecode.Wait( TestContext.Current.CancellationToken );

            return 1;
        } ) );

        Assert.True( decodeEntered.Wait( TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken ) );
        var flatten = Task.Run( ( ) => slot.RunLargeWork( TestContext.Current.CancellationToken, ( ) =>
        {
            sanitizeEntered.Set( );
            releaseSanitize.Wait( TestContext.Current.CancellationToken );

            return 2;
        } ) );

        Task<int>? next = null;
        try
        {
            Assert.False( sanitizeEntered.Wait( TimeSpan.FromMilliseconds( 100 ), TestContext.Current.CancellationToken ),
                "Flattening must wait for the active decode's peak memory" );

            releaseDecode.Set( );
            Assert.True( sanitizeEntered.Wait( TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken ) );
            next = Task.Run( ( ) => slot.Run( TestContext.Current.CancellationToken, ( ) => 3 ) );
            await Assert.ThrowsAsync<TimeoutException>( async ( ) =>
                await next.WaitAsync( TimeSpan.FromMilliseconds( 100 ), TestContext.Current.CancellationToken ) );
        }
        finally
        {
            releaseDecode.Set( );
            releaseSanitize.Set( );
            Assert.Equal( 1, await first );
            Assert.Equal( 2, await flatten );
            if ( next is not null )
            {
                Assert.Equal( 3, await next );
            }
        }
    }

    [Fact]
    public async Task CancelingAnEnteredDecodeDoesNotAdmitAnImportUntilTheCodecReturns( )
    {
        var slot = new ImageDecodeSlot( );
        using var entered = new ManualResetEventSlim( );
        using var release = new ManualResetEventSlim( );
        using var stop = new CancellationTokenSource( );
        var first = Task.Run( ( ) => slot.Run( stop.Token, ( ) =>
        {
            entered.Set( );
            release.Wait( TestContext.Current.CancellationToken );

            return 1;
        } ), TestContext.Current.CancellationToken );

        Assert.True( entered.Wait( TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken ) );
        stop.Cancel( );
        var import = Task.Run( ( ) => slot.Run( TestContext.Current.CancellationToken, ( ) => 2 ), TestContext.Current.CancellationToken );
        try
        {
            await Assert.ThrowsAsync<TimeoutException>( async ( ) =>
                await import.WaitAsync( TimeSpan.FromMilliseconds( 100 ), TestContext.Current.CancellationToken ) );
        }
        finally
        {
            release.Set( );
            Assert.Equal( 1, await first );
            Assert.Equal( 2, await import );
        }
    }
}
