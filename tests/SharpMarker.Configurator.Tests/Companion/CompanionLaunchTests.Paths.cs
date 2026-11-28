using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// A standalone Settings launch expands its typed configuration path once, where it reads it, as every configured path is expanded; the
/// path an overlay hands over is resolved already and is kept as it is.
/// </summary>
public sealed class CompanionLaunchPathTests : IDisposable
{
    /// <summary>A variable only this class sets, naming the folder that holds the settings file.</summary>
    private const string Folder = "WAYSCRIBER_COMPANION_LAUNCH_TEST_DIR";

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-companion-paths-" );

    public void Dispose( ) => _root.Delete( true );

    [Theory]
    [InlineData( "$" + Folder + "/settings.json" )]
    [InlineData( "${" + Folder + "}/settings.json" )]
    [InlineData( "%" + Folder + "%/settings.json" )]
    public void AStandaloneLaunchOpensTheFileItsVariableNames( string typed )
    {
        Environment.SetEnvironmentVariable( Folder, _root.FullName );
        var file = Path.Combine( _root.FullName, "settings.json" );
        File.WriteAllText( file, "{\"drawing\":{\"fontSize\":33}}" );

        var editor = Assert.IsType<CompanionLaunch.Editor>( CompanionLaunch.Parse( ["--config", typed], null ) );
        var store = new ConfigurationStore( new AppPaths( _root.FullName, _root.FullName, _root.FullName, _root.FullName ), editor.ConfigPath );

        Assert.Equal( file, store.WritePath );
        Assert.Equal( 33, store.Load( ).Config.Drawing.FontSize );
    }

    /// <summary>A leading ~ is the home folder; only the path is resolved, nothing there is read or written.</summary>
    [Fact]
    public void AStandaloneLaunchExpandsALeadingTilde( )
    {
        var home = Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );

        var editor = Assert.IsType<CompanionLaunch.Editor>( CompanionLaunch.Parse( ["--config", "~/settings.json", "--section", "ui"], null ) );

        Assert.Equal( Path.Combine( home, "settings.json" ), editor.ConfigPath );
    }

    /// <summary>The overlay resolved its path before handing it over, so a literal "$" in it is not expanded a second time.</summary>
    [Fact]
    public void APathTheOverlayHandsOverIsNotExpandedAgain( )
    {
        Environment.SetEnvironmentVariable( Folder, _root.FullName );
        var resolved = Path.Combine( _root.FullName, "$" + Folder, "settings.json" );

        var editor = Assert.IsType<CompanionLaunch.Editor>( CompanionLaunch.Parse( ["--owner-pipe", "--config", resolved], null ) );
        var store = new ConfigurationStore( new AppPaths( _root.FullName, _root.FullName, _root.FullName, _root.FullName ), editor.ConfigPath );

        Assert.Equal( resolved, editor.ConfigPath );
        Assert.Equal( resolved, store.WritePath );
    }
}
