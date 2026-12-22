using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class StartupLanguageTests
{
    [Fact]
    public void ASessionThatDoesNotOpenIsToldInTheSelectedLanguage( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-startup-language-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Directory.CreateDirectory( paths.StateDirectory );
            File.WriteAllText( paths.DefaultSession, "invalid session" );
            var configuration = new ConfigurationStore( paths );
            Assert.True( configuration.Save( new( ) { Ui = new( ) { Language = UiLanguageNames.SimplifiedChinese } } ).Success );
            using var app = new ActiveApplication( LaunchOptions.Parse( ["--active"] ), paths, configuration, configuration.Load( ),
                ApplicationTestLanguages.Create( ), new SharpMarker.Services.Images.ConfiguratorRunner( ).RunAsync,
                root.FullName, TestDesktopTools.Create( ) );

            var controller = ( InteractionController ) typeof( ActiveApplication )
                .GetField( "_controller", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic )!
                .GetValue( app )!;

            var text = string.Join( " ", controller.Build( ).Select( node => (node.Payload as WidgetVisual)?.Label ) );
            Assert.Contains( PseudoLocale.Expand( "the file is not valid JSON" ), text );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
