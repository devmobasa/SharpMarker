using System.Runtime.Versioning;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Services.Portals;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class CaptureFolderLauncherTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-capture-folder-" ).FullName;

    /// <summary>A helper that cannot start, so a test that reaches it says so and nothing opens on the desktop.</summary>
    private DesktopHelper MissingHelper => new( Path.Combine( _root, "missing-helper" ) );

    [Fact]
    public async Task TheConfiguredDirectoryIsCreatedBeforeThePortalAndSuccessDoesNotRunTheFallback( )
    {
        var directory = Path.Combine( _root, "captures # 你好" );
        string? received = null;
        var opener = new CaptureFolderLauncher( NullLogger.Instance, MissingHelper, ( path, _ ) =>
        {
            Assert.True( Directory.Exists( path ) );
            received = path;

            return Task.FromResult( new PortalFolderResult( null ) );
        } );

        Assert.Null( await opener.OpenAsync( directory, TestContext.Current.CancellationToken ) );
        Assert.Equal( directory, received );
    }

    [Fact]
    public async Task AnUnavailablePortalFallsBackWithOneEscapedFileUriArgument( )
    {
        using var helper = new StandInTool( "printf '%s\\n' \"$#\" \"$1\" > \"$0.args\"\n" );
        var directory = Path.Combine( _root, "capture # ? % ü" );
        var unavailable = new PortalFolderResult( new DiagnosticWorkerNotice( "No portal" ), true );
        var opener = new CaptureFolderLauncher( NullLogger.Instance, new( helper.Path ), ( _, _ ) => Task.FromResult( unavailable ) );

        Assert.Null( await opener.OpenAsync( directory, TestContext.Current.CancellationToken ) );
        Assert.Equal( ["1", new Uri( directory ).AbsoluteUri], File.ReadAllLines( helper.Path + ".args" ) );
    }

    [Fact]
    public async Task APortalRefusalDoesNotOpenAnotherApplication( )
    {
        var refused = new PortalFolderResult( new DiagnosticWorkerNotice( "Refused" ) );
        var opener = new CaptureFolderLauncher( NullLogger.Instance, MissingHelper, ( _, _ ) => Task.FromResult( refused ) );

        Assert.Equal( "Refused", (await opener.OpenAsync( _root, TestContext.Current.CancellationToken ))?.Format( UiText.English ) );
    }

    [Fact]
    public async Task DirectoryAndHelperFailuresAreVisibleAndNeverOpenTheDesktop( )
    {
        var file = Path.Combine( _root, "file" );
        File.WriteAllText( file, "occupied" );
        var calls = 0;
        var opener = new CaptureFolderLauncher( NullLogger.Instance, MissingHelper, ( _, _ ) =>
        {
            calls++;

            return Task.FromResult( new PortalFolderResult( new DiagnosticWorkerNotice( "Unavailable" ), true ) );
        } );

        var fileFailure = await opener.OpenAsync( file, TestContext.Current.CancellationToken );
        Assert.StartsWith( "Could not open capture folder:", fileFailure?.Format( UiText.English ) );
        Assert.Equal( 0, calls );
        var helperFailure = await opener.OpenAsync( _root, TestContext.Current.CancellationToken );
        Assert.Equal( "Could not open capture folder: Start", helperFailure?.Format( UiText.English ) );
        Assert.Equal( 1, calls );
    }

    [Fact]
    public async Task CancellationAfterThePortalDoesNotStartTheFallback( )
    {
        using var stop = new CancellationTokenSource( );
        var opener = new CaptureFolderLauncher( NullLogger.Instance, MissingHelper, ( _, _ ) =>
        {
            stop.Cancel( );

            return Task.FromResult( new PortalFolderResult( new DiagnosticWorkerNotice( "Canceled" ), true ) );
        } );

        Assert.StartsWith( "Could not open capture folder:", (await opener.OpenAsync( _root, stop.Token ))?.Format( UiText.English ) );
    }

    [Fact]
    public async Task TheFallbackProcessFailureUsesTheSelectedErrorCaption( )
    {
        var unavailable = new PortalFolderResult( WorkerNoticeId.SessionBusMissing, true );
        var opener = new CaptureFolderLauncher( NullLogger.Instance, MissingHelper, ( _, _ ) => Task.FromResult( unavailable ) );
        var notice = await opener.OpenAsync( _root, TestContext.Current.CancellationToken );
        Assert.NotNull( notice );
        Assert.Contains( PseudoLocale.Expand( "Start" ), notice.Format( PseudoLocale.Text ), StringComparison.Ordinal );
        Assert.Equal( "Could not open capture folder: Start", notice.Format( UiText.English ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
