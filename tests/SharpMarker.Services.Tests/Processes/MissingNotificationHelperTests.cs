using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class MissingNotificationHelperTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AnInstalledNonExecutableNotifierKeepsItsStartFailure( )
    {
        using var helper = new StandInTool( "exit 0\n" );
        File.SetUnixFileMode( helper.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite );
        var result = await DesktopNotification.ShowAsync( "Test", "Test", TestContext.Current.CancellationToken, helper: helper.Path );

        Assert.False( result.Success );
        Assert.Equal( ProcessFailure.Start, result.Failure );
        Assert.Null( result.Feedback );
        Assert.Equal( ProcessNotices.Failure( ProcessFailure.Start ), ProcessNotices.Exit( result ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task MissingNotifierNamesItsPurpose( )
    {
        var result = await DesktopNotification.ShowAsync( "Test", "Test", TestContext.Current.CancellationToken,
            helper: "/nonexistent-wayscriber-test-notify-send" );
        Assert.False( result.Success );
        Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.NotificationHelperMissing ), ProcessNotices.Exit( result ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task ReplacingNotificationsReportTheMissingHelperToTheirOwner( )
    {
        WorkerNotice? feedback = null;
        var notification = new ReplacingDesktopNotification( "/nonexistent-wayscriber-test-notify-send", completed: result => feedback = result.Feedback );
        await notification.ShowAsync( "Test", "Test", TestContext.Current.CancellationToken );
        Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.NotificationHelperMissing ), feedback );
    }
}
