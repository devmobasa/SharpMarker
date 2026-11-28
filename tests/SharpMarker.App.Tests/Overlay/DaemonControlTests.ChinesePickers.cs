using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    [Theory]
    [InlineData( false, "--pick-png", "导入已取消" )]
    [InlineData( true, "--pick-session", "打开会话已取消" )]
    public void BothFallbackPickersReceiveTheOwnersChineseSnapshot( bool session, string flag, string notice )
    {
        using var companion = new StandInTool(
            "printf '%s\\n' \"$@\" > \"$0.args\"\nprintf '{\"event\":\"ready\"}\\n{\"event\":\"cancelled\"}\\n'\n",
            "SharpMarker.Configurator" );
        var previous = Environment.GetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS" );
        Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", null );
        try
        {
            using var daemon = new Daemon( language: UiLanguageNames.SimplifiedChinese, companionDirectory: companion.Folder );
            daemon.Controller.ConfigureSessions( new( "Saved session", FileOperationsAvailable: true ) );
            var effect = PickerEffect( daemon, session );
            daemon.Dispatch( effect );
            daemon.DrainUntil( ( ) => daemon.Controller.State.Notices.Text == notice );
            Assert.Equal( [flag, "--ui-language", "zh-CN"], File.ReadAllLines( companion.Path + ".args" ) );
            Assert.Null( daemon.Overlay );
        }
        finally
        {
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", previous );
        }
    }

    private static Effect PickerEffect( Daemon daemon, bool session )
    {
        if ( !session )
        {
            var import = daemon.Controller.Execute( CommandNames.ImportImageScene );

            return Assert.Single( import.Effects.OfType<OpenFileDialog>( ) );
        }

        daemon.Controller.Execute( CommandNames.OpenSessionPanel );
        daemon.Controller.Handle( new KeyEvent( 0, KeyCode.ArrowDown, "", true, false, Modifiers.None ) );
        var outcome = daemon.Controller.Handle( new KeyEvent( 0, KeyCode.Enter, "", true, false, Modifiers.None ) );

        return Assert.Single( outcome.Effects.OfType<SessionFileRequest>( ) );
    }
}
