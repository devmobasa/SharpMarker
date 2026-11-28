using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class StartupLanguageTests
{
    [Fact]
    public void ASessionRestoreFailureKeepsTheSameSelectedNotificationTitle( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-startup-language-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Directory.CreateDirectory( paths.StateDirectory );
            File.WriteAllText( paths.DefaultSession, "invalid session" );
            var configuration = new ConfigurationStore( paths );
            Assert.True( configuration.Save( new( ) { Ui = new( ) { Language = UiLanguageNames.SimplifiedChinese } } ).Success );
            var failure = Assert.Throws<SessionRestoreException>( ( ) =>
            {
                using var app = new ActiveApplication( LaunchOptions.Parse( ["--active"] ), paths, configuration, configuration.Load( ),
                    ApplicationTestLanguages.Create( ), new SharpMarker.Services.Images.ConfiguratorRunner( ).RunAsync,
                    root.FullName, TestDesktopTools.Create( ) );
            } );

            Assert.Equal( PseudoLocale.Expand( "Wayscriber could not start" ), failure.NotificationTitle );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
