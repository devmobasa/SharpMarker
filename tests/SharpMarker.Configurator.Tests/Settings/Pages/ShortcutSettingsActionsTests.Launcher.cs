using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;

namespace SharpMarker.Configurator.Tests;

public sealed partial class ShortcutSettingsActionsTests
{
    [AvaloniaTheory]
    [InlineData( false, "GNOME needs an absolute path to Wayscriber. Install Wayscriber, then apply the shortcut again." )]
    [InlineData( true, "GNOME 需要 Wayscriber 的绝对路径。请先安装 Wayscriber，再应用快捷键。" )]
    public void ApplyingWithoutAnAbsoluteLauncherExplainsTheFailureInTheSelectedLanguage( bool chinese, string expected )
    {
        var text = chinese ? SimplifiedChineseEditorTests.Text( ) : ConfiguratorText.English;
        var calls = 0;
        var setup = new ShortcutSetup( ShortcutBackend.Gnome, "wayscriber", ( _, _ ) =>
        {
            calls++;

            return Task.FromResult( new ProcessResult( 0, [], "" ) );
        } );
        var actions = new ShortcutSettingsActions( text.Background, _ => Task.FromResult( setup ),
            ( ) => "<Super>g", ( ) => Task.FromResult<string?>( null ) );
        var window = new Window { Content = actions.View, Width = 800, Height = 400 };
        window.Show( );
        try
        {
            var apply = AboutWindowTests.Find<Button>( window, ShortcutSettingsActions.ApplyName );
            AboutWindowTests.Click( apply );
            Dispatcher.UIThread.RunJobs( );

            Assert.Equal( expected, AboutWindowTests.Find<TextBlock>( window, ShortcutSettingsActions.StatusName ).Text );
            Assert.True( apply.IsEffectivelyEnabled );
            Assert.Equal( 0, calls );
        }
        finally
        {
            window.Close( );
        }
    }
}
