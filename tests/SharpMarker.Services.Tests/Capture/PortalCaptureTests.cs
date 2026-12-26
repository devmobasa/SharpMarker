using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class PortalCaptureTests
{
    [Fact( Timeout = 20_000 )]
    public async Task ConsentCanOutlastTheTenSecondStartupDeadline( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-consent-" );
        try
        {
            var file = Path.Combine( root.FullName, "screenshot.png" );
            File.WriteAllBytes( file, [1, 2, 3] );
            using var bus = PrivateBus.Start( );
            await using var portal = await FakePortal.StartAsync( bus.Address, new( FakeMode.RespondWhenReleased, Uri: new Uri( file ).AbsoluteUri ) );
            var clock = ManualTimeProvider.Still( );
            var logger = new OpenedLogger( );
            var work = new PortalCaptureService( logger, bus.Address, clock ).CaptureAsync( "full", TestContext.Current.CancellationToken );

            await portal.Call.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken );
            await logger.Opened.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken );
            Assert.Equal( [TimeSpan.FromSeconds( 10 )], clock.ArmedTimers( ) );
            clock.Advance( TimeSpan.FromSeconds( 11 ) );
            Assert.Empty( clock.ArmedTimers( ) );
            portal.ReleaseReply( );

            var result = await work;
            Assert.True( result.Success, result.Failure?.Format( UiText.English ) );
            Assert.Equal( new byte[] { 1, 2, 3 }, result.Png );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory( Timeout = 10_000 )]
    [InlineData( 0 )]
    [InlineData( 3 )]
    [InlineData( 4 )]
    public async Task ActualClientReceivesEarlyAndOtherPathResponses( int mode )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-next-portal-" ).FullName;

        try
        {
            var file = Path.Combine( root, "screenshot.png" );
            File.WriteAllBytes( file, [1, 2, 3] );
            using var bus = PrivateBus.Start( );
            await using var portal = await FakePortal.StartAsync( bus.Address, new( ( FakeMode ) mode, 0, new Uri( file ).AbsoluteUri ) );
            var result = await new PortalCaptureService( NullLogger.Instance, bus.Address ).CaptureAsync( "full", TestContext.Current.CancellationToken );
            Assert.True( result.Success, result.Failure?.Format( UiText.English ) );
            Assert.Equal( new byte[] { 1, 2, 3 }, result.Png );
            Assert.False( (await portal.Call).Interactive );
        }
        finally
        {
            Directory.Delete( root, recursive: true );
        }
    }

    [Fact( Timeout = 10_000 )]
    public async Task CancellationClosesTheActualPortalHandleBeforeReturning( )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, new( FakeMode.NeverRespond ) );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var work = new PortalCaptureService( NullLogger.Instance, bus.Address ).CaptureAsync( "region", stop.Token );
        var call = await portal.Call.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken );
        stop.Cancel( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => work );
        Assert.True( call.Interactive );
        Assert.Equal( call.Handle, await portal.Closed.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken ) );
    }

    private sealed class OpenedLogger : ILogger
    {
        private readonly TaskCompletionSource _opened = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public Task Opened => _opened.Task;

        public IDisposable? BeginScope<TState>( TState state ) where TState : notnull => null;

        public bool IsEnabled( LogLevel logLevel ) => logLevel == LogLevel.Debug;

        public void Log<TState>( LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter )
        {
            if ( logLevel == LogLevel.Debug )
            {
                _opened.TrySetResult( );
            }
        }
    }
}
