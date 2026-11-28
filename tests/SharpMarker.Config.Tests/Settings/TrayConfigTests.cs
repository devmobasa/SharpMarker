using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class TrayConfigTests
{
    [Theory]
    [InlineData( "{}", true, 0 )]
    [InlineData( "{\"tray\":true}", true, 0 )]
    [InlineData( "{\"tray\":false}", false, 0 )]
    [InlineData( "{\"tray\":null}", true, 1 )]
    [InlineData( "{\"tray\":\"false\"}", true, 1 )]
    [InlineData( "{\"tray\":0}", true, 1 )]
    public void TrayDefaultsOnAndRecoversInvalidValuesWithoutLosingOtherSettings( string section, bool tray, int issues )
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes( "{\"daemon\":" + section + "}" );
        var loaded = ConfigReader.Read( bytes );
        Assert.Equal( tray, loaded.Value!.Daemon.Tray );
        Assert.Equal( issues, loaded.Issues.Length );
        var roundTrip = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes( loaded.Value, ConfigJson.Default.AppConfig );
        Assert.Equal( tray, ConfigReader.Read( roundTrip )
            .Value!.Daemon.Tray );
    }
}
