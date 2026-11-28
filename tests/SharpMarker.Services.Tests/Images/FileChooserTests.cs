using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Services.Images;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

// The private portal and client share the pool within the real two-second cancellation-cleanup deadline.
[Collection( ReceivedCommandSocketCollection.Name )]
public sealed class FileChooserTests
{
    [Theory( Timeout = 10_000 )]
    [InlineData( 0 )]
    [InlineData( 2 )]
    [InlineData( 3 )]
    [InlineData( 4 )]
    public async Task TheActualChooserAcceptsEarlyResponsesAndOnlyOneLocalFile( int mode )
    {
        using var bus = PrivateBus.Start( );
        var uri = new Uri( Path.Combine( Path.GetTempPath( ), "selected image.png" ) ).AbsoluteUri;
        await using var portal = await FakePortal.StartAsync( bus.Address, new( ( FakeMode ) mode, 0, uri ) );
        var chooser = new PortalFileChooser( NullLogger.Instance, Shortcuts.ServiceText.English.FileChoosers, bus.Address );
        var result = await chooser.OpenPngAsync( "Choose PNG", TestContext.Current.CancellationToken );
        var selected = Assert.IsType<FileChooserOutcome.Selected>( result );
        Assert.Equal( new Uri( uri ).LocalPath, selected.Path );
        var call = await portal.Call;
        Assert.Equal( "", call.ParentWindow );
        Assert.False( call.Multiple );
        Assert.Equal( new[] { "PNG and JPEG images:0:*.png,0:*.jpg,0:*.jpeg,1:image/png,1:image/jpeg" }, call.Filters );
    }

    [Fact( Timeout = 10_000 )]
    public async Task OnceTheHandleIsOpenThePersonsWaitHasNoTenSecondTimeout( )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.NeverRespond( ) );
        var clock = new ManualTimeProvider( timestamp: 0, utcNow: DateTimeOffset.UnixEpoch, timers: ManualTimeProvider.TimerScheduling.Manual );
        var logger = new OpenedLogger( );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var work = new PortalFileChooser( logger, Shortcuts.ServiceText.English.FileChoosers, bus.Address, clock ).OpenPngAsync( "PNG", stop.Token );
        await logger.Opened.Task.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken );
        clock.Advance( TimeSpan.FromMilliseconds( 20_000 ) );
        Assert.False( work.IsCompleted );
        stop.Cancel( );
        Assert.IsType<FileChooserOutcome.Cancelled>( await work );
    }

    [Theory]
    [InlineData( "org.freedesktop.DBus.Error.ServiceUnknown", true )]
    [InlineData( "org.freedesktop.DBus.Error.NameHasNoOwner", true )]
    [InlineData( "org.freedesktop.DBus.Error.UnknownObject", true )]
    [InlineData( "org.freedesktop.DBus.Error.UnknownInterface", true )]
    [InlineData( "org.freedesktop.DBus.Error.UnknownMethod", true )]
    [InlineData( "org.freedesktop.portal.Error.Failed", false )]
    [InlineData( "org.freedesktop.DBus.Error.AccessDenied", false )]
    public void OnlyMissingPortalErrorsAuthorizeAFallback( string name, bool fallback )
    {
        var result = PortalFileChooser.MapCallError( name, "broken" );
        Assert.Equal( fallback, result is FileChooserOutcome.Unavailable );
        Assert.Equal( "broken", result.Failure?.Format( UiText.English ) );
    }

    [Theory]
    [InlineData( 3 )]
    [InlineData( 500 )]
    public void ResponseTwoRetainsElapsedTimeToDistinguishABrokenBackendFromCancel( int milliseconds )
    {
        var ended = Assert.IsType<FileChooserOutcome.Ended>( PortalFileChooser.MapResponse( 2, null, TimeSpan.FromMilliseconds( milliseconds ) ) );
        Assert.Equal( TimeSpan.FromMilliseconds( milliseconds ), ended.AfterRequest );
        Assert.Equal( milliseconds < 250 ? "The desktop file chooser did not open" : null, ended.Failure?.Format( UiText.English ) );
    }

    [Fact( Timeout = 10_000 )]
    public async Task CancelBeforeTheHandleReplyClosesItWhenTheReplyArrives( )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.ReplyWhenReleased( ) );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var work = new PortalFileChooser( NullLogger.Instance, Shortcuts.ServiceText.English.FileChoosers, bus.Address ).OpenPngAsync( "PNG", stop.Token );
        var call = await portal.Call.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken );
        stop.Cancel( );
        portal.ReleaseReply( );
        Assert.IsType<FileChooserOutcome.Cancelled>( await work );
        Assert.Equal( call.Handle, await portal.Closed.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken ) );
    }

    [Fact( Timeout = 10_000 )]
    public async Task CancelAlwaysClosesTheRequestOnItsOriginalConnection( )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.NeverRespond( ) );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var work = new PortalFileChooser( NullLogger.Instance, Shortcuts.ServiceText.English.FileChoosers, bus.Address ).OpenPngAsync( "PNG", stop.Token );
        var call = await portal.Call.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken );
        stop.Cancel( );
        Assert.IsType<FileChooserOutcome.Cancelled>( await work );
        Assert.Equal( call.Handle, await portal.Closed.WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken ) );
    }
}
