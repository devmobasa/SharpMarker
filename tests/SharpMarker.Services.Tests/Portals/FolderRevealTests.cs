using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using SharpMarker.Services.Portals;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>Settings' Reveal file, with stand-ins for the portal and the desktop helper so nothing opens on the desktop.</summary>
[SupportedOSPlatform( "linux" )]
public sealed class FolderRevealTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-folder-reveal-" )
        .FullName;

    [Fact]
    public async Task ThePortalIsAskedForTheFolderThatHoldsTheSessionAndTheHelperIsNotRun( )
    {
        var file = Path.Combine( _root, "Lecture.wayscriber" );
        string? received = null;
        var reveal = new FolderReveal( ( folder, _ ) =>
        {
            received = folder;

            return Task.FromResult( new PortalFolderResult( null ) );
        }, new DesktopHelper( Path.Combine( _root, "missing-helper" ) ) );

        Assert.Equal( FolderRevealOutcome.Opened, await reveal.RevealAsync( file, TestContext.Current.CancellationToken ) );
        Assert.Equal( _root, received );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AnUnavailablePortalFallsBackToTheHelperWithTheFoldersUri( )
    {
        using var helper = new StandInTool( "printf '%s\\n' \"$#\" \"$1\" > \"$0.args\"\n" );
        var unavailable = new PortalFolderResult( new DiagnosticWorkerNotice( "No portal" ), true );
        var reveal = new FolderReveal( ( _, _ ) => Task.FromResult( unavailable ), new DesktopHelper( helper.Path ) );

        var outcome = await reveal.RevealAsync( Path.Combine( _root, "Lecture.wayscriber" ), TestContext.Current.CancellationToken );

        Assert.Equal( FolderRevealOutcome.Opened, outcome );
        Assert.Equal( ["1", new Uri( _root ).AbsoluteUri], File.ReadAllLines( helper.Path + ".args" ) );
    }

    [Fact]
    public async Task AMissingFolderIsReportedWithoutAskingAnything( )
    {
        var calls = 0;
        var reveal = new FolderReveal( ( _, _ ) =>
        {
            calls++;

            return Task.FromResult( new PortalFolderResult( null ) );
        }, new DesktopHelper( Path.Combine( _root, "missing-helper" ) ) );

        var outcome = await reveal.RevealAsync( Path.Combine( _root, "gone", "Lecture.wayscriber" ), TestContext.Current.CancellationToken );

        Assert.Equal( FolderRevealOutcome.FolderMissing, outcome );
        Assert.Equal( 0, calls );
    }

    [Fact]
    public async Task APortalRefusalOrAFailedHelperIsAFailure( )
    {
        var refused = new FolderReveal( ( _, _ ) => Task.FromResult( new PortalFolderResult( new DiagnosticWorkerNotice( "Refused" ) ) ),
            new DesktopHelper( Path.Combine( _root, "missing-helper" ) ) );

        var unavailable = new FolderReveal( ( _, _ ) => Task.FromResult( new PortalFolderResult( new DiagnosticWorkerNotice( "None" ), true ) ),
            new DesktopHelper( Path.Combine( _root, "missing-helper" ) ) );

        var file = Path.Combine( _root, "Lecture.wayscriber" );
        Assert.Equal( FolderRevealOutcome.Failed, await refused.RevealAsync( file, TestContext.Current.CancellationToken ) );
        Assert.Equal( FolderRevealOutcome.Failed, await unavailable.RevealAsync( file, TestContext.Current.CancellationToken ) );
    }

    /// <summary>
    /// A file manager that does not fork keeps the helper running past its start. It is left open, never killed, and the folder counts as
    /// opened, as for the capture folder and the tray.
    /// </summary>
    [Fact( Timeout = 10_000 )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AFileManagerThatDoesNotForkIsLeftOpenAndTheFolderCountsAsOpened( )
    {
        using var helper = new StandInTool( "echo $$ > \"$0.pid\"\nexec sleep 30\n" );
        var unavailable = new PortalFolderResult( new DiagnosticWorkerNotice( "No portal" ), true );
        var reveal = new FolderReveal( ( _, _ ) => Task.FromResult( unavailable ), new DesktopHelper( helper.Path ), TimeSpan.FromMilliseconds( 200 ) );

        var outcome = await reveal.RevealAsync( Path.Combine( _root, "Lecture.wayscriber" ), TestContext.Current.CancellationToken );

        Assert.Equal( FolderRevealOutcome.Opened, outcome );
        Assert.True( SpinWait.SpinUntil( ( ) => File.Exists( helper.Path + ".pid" ), TimeSpan.FromSeconds( 2 ) ) );
        using var manager = Process.GetProcessById( int.Parse( File.ReadAllText( helper.Path + ".pid" ).Trim( ), CultureInfo.InvariantCulture ) );
        try
        {
            Assert.False( manager.WaitForExit( TimeSpan.FromMilliseconds( 300 ) ) );
        }
        finally
        {
            manager.Kill( );
        }
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
