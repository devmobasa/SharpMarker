using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class UpdateCheckConfigTests
{
    [Theory]
    [InlineData( "{}", false, 24 )]
    [InlineData( "{\"updateCheck\":true,\"updateCheckHours\":6}", true, 6 )]
    [InlineData( "{\"updateCheckHours\":0}", false, 1 )]
    [InlineData( "{\"updateCheckHours\":100000}", false, 720 )]
    public void TheAutomaticCheckIsOffByDefaultAndItsIntervalIsBounded( string section, bool check, int hours )
    {
        var loaded = ConfigReader.Read( System.Text.Encoding.UTF8.GetBytes( "{\"daemon\":" + section + "}" ) )
            .Value!.Normalize( );

        Assert.Equal( check, loaded.Daemon.UpdateCheck );
        Assert.Equal( hours, loaded.Daemon.UpdateCheckHours );
    }

    [Theory]
    [InlineData( "{}", true )]
    [InlineData( "{\"updateNotify\":false}", false )]
    public void UpdateNotificationsAreOnByDefaultAndRoundTrip( string section, bool notify )
    {
        var loaded = ConfigReader.Read( System.Text.Encoding.UTF8.GetBytes( "{\"daemon\":" + section + "}" ) )
            .Value!.Normalize( );

        Assert.Equal( notify, loaded.Daemon.UpdateNotify );
        var saved = ConfigReader.Read( System.Text.Encoding.UTF8.GetBytes( ConfigurationStore.Format( loaded ) ) );
        Assert.Empty( saved.Issues );
        Assert.Equal( notify, saved.Value!.Daemon.UpdateNotify );
        Assert.Contains( "\"updateNotify\": " + (notify ? "true" : "false"), ConfigurationStore.Format( loaded ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( "", false )]
    [InlineData( " https://updates.example/latest.json ", true )]
    public void FeedSettingsNormalizeAndRoundTrip( string url, bool includePreReleases )
    {
        var config = new AppConfig { Daemon = new( ) { UpdateFeedUrl = url, UpdateIncludePreReleases = includePreReleases } }.Normalize( );
        var loaded = ConfigReader.Read( System.Text.Encoding.UTF8.GetBytes( ConfigurationStore.Format( config ) ) );

        Assert.Empty( loaded.Issues );
        Assert.Equal( url.Trim( ), loaded.Value!.Daemon.UpdateFeedUrl );
        Assert.Equal( includePreReleases, loaded.Value.Daemon.UpdateIncludePreReleases );
    }
}
