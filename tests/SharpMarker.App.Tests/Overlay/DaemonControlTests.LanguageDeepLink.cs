using SharpMarker.Config;
using SharpMarker.Services.Images;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Theory]
    [InlineData( UiLanguageNames.English, "Interface language…" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, "界面语言…" )]
    public async Task TrayLanguageCommandLaunchesTheCompanionWithAValidatedFieldAndTheOwnersLanguage( string language, string caption )
    {
        var root = Directory.CreateTempSubdirectory( "sm-language-launch-" );
        try
        {
            // The bundle lookup needs an executable path, but the injected launcher never starts it.
            File.WriteAllText( Path.Combine( root.FullName, "SharpMarker.Configurator" ), "" );
            var called = new TaskCompletionSource<HelperCommand>( TaskCreationOptions.RunContinuationsAsynchronously );
            using var daemon = new Daemon( launcher: ( command, _ ) =>
            {
                called.SetResult( command );

                return Task.FromResult( new CompanionResult( null ) );
            }, companionDirectory: root.FullName, language: language );
            var snapshot = new TrayMenuModel( ).Capture( daemon.Controller, shown: false, ApplicationLanguages.Shipped.Resolve( language ).Text.Tray );
            var item = Assert.Single( snapshot.Items, item => item.Label == caption );
            daemon.Handle( new TrayRequested( Assert.IsType<SharpMarker.Services.Tray.TrayAction>( item.Action ) ) );
            daemon.DrainUntil( ( ) => called.Task.IsCompleted );
            var command = await called.Task;
            var arguments = command.Arguments;
            Assert.Equal( ["--owner-pipe", "--config"], arguments.Take( 2 ) );
            Assert.EndsWith( "config.json", arguments[2], StringComparison.Ordinal );
            Assert.Equal( ["--section", "ui", "--field", "ui.language", "--ui-language", language], arguments.Skip( 3 ) );
            Assert.Null( daemon.Overlay );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
