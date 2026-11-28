using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Tray;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class ReleaseMenuTests
{
    private const int NotificationCount = 2;

    [Fact( Timeout = 10_000 )]
    public async Task AReleaseTheFeedFindsLeadsTheMenuAndOpensItsPageUntilTheFeedSaysOtherwise( )
    {
        using var git = new StandInTool( "exit 93" );
        using var helper = new StandInTool( "printf '%s\\n' \"$#\" \"$1\" >> \"$0.calls\"\n" );
        await using var notifier = new RecordedTool( NotificationCount, "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        var feed = new DaemonControlTests.PublishedFeed( );
        using var daemon = DaemonControlTests.UpdateDaemon( git, notifier.Tool, false, feed, new DesktopHelper( helper.Path ), " " );
        var menu = new TrayMenuModel( );
        Assert.Equal( "Show overlay", Snapshot( ).Items.Single( item => item.Id == 1 ).Label );

        daemon.CheckUpdates( manual: true );
        daemon.DrainUntil( ( ) => !daemon.Desktop.CheckingUpdates );

        var offered = Snapshot( );
        Assert.Equal( "Update available: 0.2.0", offered.Items[1].Label );
        Assert.True( offered.Items[2].Separator );
        daemon.Handle( new TrayRequested( Assert.IsType<TrayAction>( offered.Items[1].Action ) ) );
        daemon.DrainUntil( ( ) => helper.Calls( ).Length == 2 );

        Assert.Equal( ["1", "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0"], helper.Calls( ) );

        feed.Version = "0.1.0";
        daemon.CheckUpdates( manual: true );
        daemon.DrainUntil( ( ) => feed.Calls == 2 && !daemon.Desktop.CheckingUpdates );

        Assert.Equal( "Show overlay", Snapshot( ).Items.Single( item => item.Id == 1 ).Label );

        TraySnapshot Snapshot( ) => menu.Capture( daemon.Controller, false, TrayText.English, daemon.Desktop.AvailableRelease );
    }
}
