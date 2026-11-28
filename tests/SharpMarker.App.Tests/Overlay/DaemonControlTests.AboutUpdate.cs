using SharpMarker.App;
namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    private const string ReleasePage = "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0";

    /// <summary>
    /// About shows "Update available" as Wayscriber's About does: the release the last feed answer found, the one the tray offers, goes to
    /// About with its page after the build snapshot; with none known, About is opened as before.
    /// </summary>
    [Fact]
    public void AboutIsToldTheReleaseTheTrayOffers( )
    {
        using var daemon = new Daemon( );
        var plain = daemon.AboutArguments( );

        Assert.Equal( ["--owner-pipe", "--about", "--app-build"], plain[..3] );
        Assert.DoesNotContain( "--update-available", plain );

        // An automatic feed answer, with notifications off so it shows none on the desktop.
        var config = daemon.Settings.Config;
        daemon.Settings.Adopt( config with { Daemon = config.Daemon with { UpdateNotify = false } } );
        var release = new ReleaseAvailableNotice( "0.2.0", "0.1.0", ReleasePage );
        daemon.Handle( new UpdateChecked( new( release, "release:0.2.0" ), Manual: false ) );

        Assert.Equal( [.. plain, "--update-available", "0.2.0", ReleasePage], daemon.AboutArguments( ) );
    }
}
