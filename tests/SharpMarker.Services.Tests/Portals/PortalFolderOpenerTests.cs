using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Portals;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class PortalFolderOpenerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-folder-opener-" ).FullName;

    [Fact]
    public async Task WithoutASessionBusItReportsWhyInsteadOfThrowing( )
    {
        var opener = new PortalFolderOpener( NullLogger.Instance, busAddress: " " );

        var failure = await opener.OpenAsync( "/tmp", TestContext.Current.CancellationToken );
        Assert.Equal( "No session bus", failure?.Format( UiText.English ) );
    }

    [Fact]
    public async Task AnUnreachableBusIsAFailedOpenNotACrash( )
    {
        var opener = new PortalFolderOpener( NullLogger.Instance, busAddress: "unix:path=/nonexistent/sm-folder-opener-bus" );

        var failure = await opener.OpenAsync( SavedPng( ), TestContext.Current.CancellationToken );
        Assert.Equal( "The folder could not be opened", failure?.Format( UiText.English ) );
    }

    [Theory( Timeout = 10_000 )]
    [InlineData( 0 )]
    [InlineData( 1 )]
    public async Task TheSavedFileReachesOpenDirectoryAsADescriptorNotAFileUri( int mode )
    {
        var saved = SavedPng( );
        var expected = NativeFiles.ResolvePath( saved );
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, new( ( FakeMode ) mode ) );

        var failure = await new PortalFolderOpener( NullLogger.Instance, bus.Address ).OpenAsync( saved, TestContext.Current.CancellationToken );

        Assert.Null( failure );
        var call = Assert.Single( portal.OpenUriCalls );
        Assert.Equal( "OpenDirectory", call.Method );
        Assert.Null( call.Uri );
        Assert.Equal( expected, call.Descriptor );
        Assert.Equal( ["handle_token"], call.Options );
        Assert.False( call.Writable );

        // The library closes a sent descriptor on its writer loop, which can finish just after the answer arrives.
        Assert.True( SpinWait.SpinUntil( ( ) => !IsOpenHere( expected ), TimeSpan.FromSeconds( 2 ) ), "The descriptor stayed open." );
    }

    [Fact( Timeout = 10_000 )]
    public async Task ALinkInPlaceOfTheSavedFileIsRefusedBeforeThePortalIsAsked( )
    {
        var link = Path.Combine( _root, "link.png" );
        File.CreateSymbolicLink( link, SavedPng( ) );
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, new( FakeMode.RespondAfterReply ) );

        var failure = await new PortalFolderOpener( NullLogger.Instance, bus.Address ).OpenAsync( link, TestContext.Current.CancellationToken );

        Assert.Equal( "The folder could not be opened", failure?.Format( UiText.English ) );
        Assert.Empty( portal.OpenUriCalls );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    [Fact( Timeout = 10_000 )]
    public async Task OpeningADirectoryPassesItsDescriptorToOpenFileSoItsParentIsNotOpened( )
    {
        var directory = Directory.CreateDirectory( Path.Combine( _root, "captures # ü" ) ).FullName;
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, new( FakeMode.RespondAfterReply ) );

        var result = await new PortalFolderOpener( NullLogger.Instance, bus.Address ).OpenDirectoryAsync( directory,
            TestContext.Current.CancellationToken );

        Assert.Null( result.Failure?.Format( UiText.English ) );
        Assert.False( result.Unavailable );
        var call = Assert.Single( portal.OpenUriCalls );
        Assert.Equal( "OpenFile", call.Method );
        Assert.Equal( NativeFiles.ResolvePath( directory ), call.Descriptor );
        Assert.Null( call.Uri );
        Assert.Equal( ["handle_token"], call.Options );
        Assert.False( call.Writable );
    }

    [Fact( Timeout = 10_000 )]
    public async Task OpeningAFileThroughALinkPassesTheResolvedFilesWritableDescriptorToOpenFile( )
    {
        var config = Path.Combine( _root, "dotfiles config.json" );
        File.WriteAllText( config, "{}" );
        var link = Path.Combine( _root, "config.json" );
        File.CreateSymbolicLink( link, config );
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, new( FakeMode.RespondAfterReply ) );

        var result = await new PortalFolderOpener( NullLogger.Instance, bus.Address ).OpenFileAsync( link, TestContext.Current.CancellationToken );

        Assert.Null( result.Failure?.Format( UiText.English ) );
        var call = Assert.Single( portal.OpenUriCalls );
        Assert.Equal( "OpenFile", call.Method );
        Assert.Equal( NativeFiles.ResolvePath( config ), call.Descriptor );
        Assert.Null( call.Uri );
        // The configuration opens for editing, so a sandboxed editor can save it through the document portal.
        Assert.Equal( ["handle_token", "writable"], call.Options );
        Assert.True( call.Writable );
    }

    [Fact( Timeout = 10_000 )]
    public async Task APageReachesOpenUriAsItsAddressAndNoFileIsOpened( )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, new( FakeMode.RespondAfterReply ) );

        var opener = new PortalFolderOpener( NullLogger.Instance, bus.Address );
        var result = await opener.OpenPageAsync( "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0", TestContext.Current.CancellationToken );

        Assert.Null( result.Failure?.Format( UiText.English ) );
        var call = Assert.Single( portal.OpenUriCalls );
        Assert.Equal( "OpenURI", call.Method );
        Assert.Equal( "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0", call.Uri );
        Assert.Null( call.Descriptor );
        Assert.Equal( ["handle_token"], call.Options );
    }

    [Theory( Timeout = 10_000 )]
    [InlineData( true )]
    [InlineData( false )]
    public async Task AnApplicationChooserForAFileOrPageWaitsForThePersonPastTheStartupBound( bool page )
    {
        var config = Path.Combine( _root, "config.json" );
        File.WriteAllText( config, "{}" );
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.NeverRespond( ) );
        var clock = new ManualTimeProvider( timestamp: 0, utcNow: DateTimeOffset.UnixEpoch, timers: ManualTimeProvider.TimerScheduling.Manual );
        var logger = new OpenedLogger( );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var opener = new PortalFolderOpener( logger, bus.Address, clock );
        var work = page ? opener.OpenPageAsync( "https://example.org/", stop.Token ) : opener.OpenFileAsync( config, stop.Token );

        await logger.WaitForOpenAsync( work, TestContext.Current.CancellationToken );
        clock.Advance( TimeSpan.FromMilliseconds( 20_000 ) );
        // A request given up on is closed at once; this one stays open until the person is done with the chooser.
        var first = await Task.WhenAny( portal.Closed, Task.Delay( 300, TestContext.Current.CancellationToken ) );
        Assert.NotSame( portal.Closed, first );
        Assert.False( work.IsCompleted );
        stop.Cancel( );
        Assert.NotNull( (await work).Failure );
        Assert.Equal( portal.OpenUriCalls.Single( ).Handle, await portal.Closed );
    }

    [Theory( Timeout = 10_000 )]
    [InlineData( "org.freedesktop.DBus.Error.UnknownMethod", true )]
    [InlineData( "org.freedesktop.DBus.Error.ServiceUnknown", true )]
    [InlineData( "org.freedesktop.DBus.Error.AccessDenied", false )]
    [InlineData( "org.freedesktop.portal.Error.Failed", false )]
    public async Task OnlyAMissingPortalAllowsTheFolderFallback( string error, bool unavailable )
    {
        var directory = Directory.CreateDirectory( Path.Combine( _root, "captures" ) ).FullName;
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.ReplyError( error ) );

        var result = await new PortalFolderOpener( NullLogger.Instance, bus.Address ).OpenDirectoryAsync( directory,
            TestContext.Current.CancellationToken );

        Assert.Equal( unavailable, result.Unavailable );
        Assert.Equal( "Not here.", result.Failure?.Format( UiText.English ) );
    }

    private string SavedPng( )
    {
        var file = Path.Combine( _root, "drawing 1.png" );
        File.WriteAllBytes( file, [137, 80, 78, 71] );

        return file;
    }

    private static bool IsOpenHere( string path ) => Directory
        .EnumerateFileSystemEntries( "/proc/self/fd" )
        .Any( link => Target( link ) == path );

    private static string? Target( string link )
    {
        try
        {
            return new FileInfo( link ).LinkTarget;
        }
        catch ( IOException )
        {
            // The descriptor closed while the list was read.
            return null;
        }
    }
}
