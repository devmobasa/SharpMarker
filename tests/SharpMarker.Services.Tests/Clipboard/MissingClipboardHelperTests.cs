using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class MissingClipboardHelperTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Linux" )]
    public async Task AnInstalledNonExecutableClipboardHelperIsNotReportedAsMissing( bool writing )
    {
        using var helper = new StandInTool( "exit 0\n" );
        File.SetUnixFileMode( helper.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite );
        var service = new ClipboardService( ManualTimeProvider.Still( ), writer: helper.Path, reader: helper.Path );
        var stop = TestContext.Current.CancellationToken;
        var result = writing ? await service.WriteAsync( "test"u8.ToArray( ), "text", stop ) : await service.ReadTextAsync( stop );

        Assert.False( result.Success );
        Assert.Null( result.Feedback );
        Assert.NotEqual( new FixedWorkerNotice( WorkerNoticeId.ClipboardHelperMissing ), ProcessNotices.Exit( result ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task MissingReaderKeepsItsTypedFailureThroughPasteNegotiation( )
    {
        var service = new ClipboardService( ManualTimeProvider.Still( ), reader: "/nonexistent-wayscriber-test-wl-paste" );
        var read = await new ShapeClipboardChannel( service ).ReadAsync( TestContext.Current.CancellationToken );
        Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.ClipboardHelperMissing ), read.Failure );
    }

    [Fact]
    public async Task MissingWriterNamesThePackageInsteadOfReportingAnEmptyClipboard( )
    {
        var service = new ClipboardService( ManualTimeProvider.Still( ), writer: "/nonexistent-wayscriber-test-wl-copy" );
        var result = await service.WriteAsync( "copy me"u8.ToArray( ), "text", TestContext.Current.CancellationToken );
        Assert.False( result.Success );
        Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.ClipboardHelperMissing ), ProcessNotices.Exit( result ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task SavedFilesPreserveTheMissingHelperOutcome( )
    {
        var service = new ClipboardService( ManualTimeProvider.Still( ), writer: "/nonexistent-wayscriber-test-wl-copy",
            reader: "/nonexistent-wayscriber-test-wl-paste" );
        var saved = new SavedFileClipboard( service );
        var result = await saved.CopyAsync( "/private/drawing.gif", null, TestContext.Current.CancellationToken );
        Assert.Equal( ClipboardFileResult.HelperMissing, result );
    }

}
