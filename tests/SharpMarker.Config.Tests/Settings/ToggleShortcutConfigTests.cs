using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class ToggleShortcutConfigTests
{
    [Theory]
    [InlineData( "Ctrl+Alt+X", "<Ctrl><Alt>x" )]
    [InlineData( "Ctrl+Alt+x", "<Ctrl><Alt>x" )]
    [InlineData( "<Alt><Control>X", "<Ctrl><Alt>x" )]
    [InlineData( "CTRL+ALT+x", "<Ctrl><Alt>x" )]
    [InlineData( "LOGO+x", "<Super>x" )]
    [InlineData( "Ctrl++", "<Ctrl><Shift>equal" )]
    [InlineData( "Ctrl+_", "<Ctrl><Shift>minus" )]
    [InlineData( "Ctrl+0", "<Ctrl>0" )]
    [InlineData( "Control+Option+Enter", "<Ctrl><Alt>Return" )]
    [InlineData( "Super+f12", "<Super>F12" )]
    [InlineData( "Super+Plus", "<Super>plus" )]
    [InlineData( "", null )]
    public void ConfigReaderCanonicalizesUserSyntaxToGtk( string trigger, string? expected )
    {
        var json = "{\"daemon\":{\"toggleShortcut\":\"" + trigger + "\"}}";
        var loaded = ConfigReader.Read( System.Text.Encoding.UTF8.GetBytes( json ) );

        Assert.Equal( expected, loaded.Value!.Daemon.ToggleShortcut );
        Assert.DoesNotContain( loaded.Issues, issue => issue.Key == "daemon.toggleShortcut" );
    }

    [Theory]
    [InlineData( "<Ctrl>g+q" )]
    [InlineData( "<NoSuchModifier>g" )]
    [InlineData( "<Ctrl>" )]
    [InlineData( "Ctrl+Alt" )]
    [InlineData( "a key with spaces" )]
    [InlineData( "Super+not_a_keysym" )]
    [InlineData( "Super+XF86Clear" )]
    [InlineData( "Super+XF86Select" )]
    [InlineData( "Super+XF86AudioPlay" )]
    public void ConfigReaderRefusesMalformedShortcutsAndKeepsOtherDaemonValues( string trigger )
    {
        var json = "{\"daemon\":{\"toggleShortcut\":\"" + trigger + "\",\"tray\":false}}";
        var loaded = ConfigReader.Read( System.Text.Encoding.UTF8.GetBytes( json ) );

        Assert.Null( loaded.Value!.Daemon.ToggleShortcut );
        Assert.False( loaded.Value.Daemon.Tray );
        Assert.Contains( loaded.Issues, issue => issue.Key == "daemon.toggleShortcut" );
    }

    [Fact]
    public void PreferredToggleRoundTripsAndAnInvalidValueDoesNotDiscardOtherDaemonSettings( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-toggle-config-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) { Daemon = new( ) { ToggleShortcut = "<Super>g", Tray = false } } ).Success );
            var loaded = store.Load( );
            Assert.Equal( "<Super>g", loaded.Config.Daemon.ToggleShortcut );
            Assert.False( loaded.Config.Daemon.Tray );
            File.WriteAllText( paths.Config, """{"daemon":{"toggleShortcut":"bad\nkey","tray":false}}""" );

            var invalid = store.Load( );

            Assert.Null( invalid.Config.Daemon.ToggleShortcut );
            Assert.False( invalid.Config.Daemon.Tray );
            Assert.Contains( invalid.Issues, issue => issue.Key == "daemon.toggleShortcut" );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
