using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Integration;

namespace SharpMarker.Configurator.Tests;

public sealed partial class ShortcutSettingsActionsTests
{
    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    public void ReadApplyAndFailureUseTheSelectedLanguageAndNeverSaveOnRead( bool chinese, bool fail )
    {
        var text = chinese ? SimplifiedChineseEditorTests.Text( ) : ConfiguratorText.English;
        var saves = 0;
        var actions = new ShortcutSettingsActions( text.Background,
            _ => Task.FromResult( new ShortcutSetup( ShortcutBackend.Portal, "/opt/wayscriber", readPortal: _ =>
                Task.FromResult( new ReceivedCommandsReport( ReceivedCommandsState.Available, [] )
                {
                    ToggleShortcut = new( true, "<Super>g", null ) { Registered = true, TriggerDescription = "Alt+F10" }
                } ) ) ), ( ) => "<Super>g", ( ) =>
            {
                saves++;

                return Task.FromResult( fail ? text.Documents.SaveFailed( text.Documents.Notices.Error( Config.SettingsError.Io ) ) : null );
            } );
        var window = new Window { Content = actions.View, Width = 800, Height = 400 };
        window.Show( );
        try
        {
            var read = AboutWindowTests.Find<Button>( window, ShortcutSettingsActions.ReadName );
            Assert.True( read.Focus( NavigationMethod.Tab ) );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            Dispatcher.UIThread.RunJobs( );
            Assert.Equal( 0, saves );
            Assert.Equal( "Alt+F10", AboutWindowTests.Find<TextBlock>( window, ShortcutSettingsActions.StatusName ).Text );
            Assert.Same( read, window.FocusManager!.GetFocusedElement( ) );

            window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            window.KeyRelease( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            var apply = AboutWindowTests.Find<Button>( window, ShortcutSettingsActions.ApplyName );
            Assert.Same( apply, window.FocusManager.GetFocusedElement( ) );
            window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            window.KeyRelease( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            Dispatcher.UIThread.RunJobs( );
            Assert.Equal( 1, saves );
            var status = AboutWindowTests.Find<TextBlock>( window, ShortcutSettingsActions.StatusName ).Text;
            Assert.Contains( fail ? text.Documents.SaveFailed( text.Documents.Notices.Error( Config.SettingsError.Io ) ) : text.Background.PortalShortcut,
                status );

            window.KeyPress( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
            window.KeyRelease( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
            Assert.Same( read, window.FocusManager.GetFocusedElement( ) );
            window.UpdateLayout( );
            var point = apply.TranslatePoint( new Avalonia.Point( apply.Bounds.Width / 2, apply.Bounds.Height / 2 ), window )!.Value;
            window.MouseDown( point, MouseButton.Left );
            window.MouseUp( point, MouseButton.Left );
            Dispatcher.UIThread.RunJobs( );
            Assert.Equal( 2, saves );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false, true, false )]
    [InlineData( true, true, false )]
    [InlineData( false, false, false )]
    [InlineData( true, false, false )]
    [InlineData( false, true, true )]
    [InlineData( true, true, true )]
    public void PortalReadExplainsAnUnassignedKeyARefusalOrNoDaemonInsteadOfEchoingTheDraft( bool chinese, bool running, bool refused )
    {
        var text = chinese ? SimplifiedChineseEditorTests.Text( ) : ConfiguratorText.English;
        var report = new ReceivedCommandsReport( running ? ReceivedCommandsState.Available : ReceivedCommandsState.DaemonNotRunning, [] )
        {
            ToggleShortcut = running ? new( false, "<Ctrl><Shift>g", refused ? "portal refused" : null ) { Registered = !refused } : null
        };
        var actions = new ShortcutSettingsActions( text.Background,
            _ => Task.FromResult( new ShortcutSetup( ShortcutBackend.Portal, "/opt/wayscriber", readPortal: _ => Task.FromResult( report ) ) ),
            ( ) => "<Super>unsaved", ( ) => throw new InvalidOperationException( "Read must not save" ) );
        var window = new Window { Content = actions.View, Width = 800, Height = 400 };
        window.Show( );
        try
        {
            var read = AboutWindowTests.Find<Button>( window, ShortcutSettingsActions.ReadName );
            read.Focus( NavigationMethod.Tab );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            Dispatcher.UIThread.RunJobs( );
            var status = AboutWindowTests.Find<TextBlock>( window, ShortcutSettingsActions.StatusName ).Text;
            var expected = running ? text.Background.ShortcutUnassigned : text.Background.ShortcutUnknown;
            if ( refused )
            {
                expected = text.Background.ShortcutUnavailable;
                Assert.Contains( "portal refused", status );
            }

            Assert.Contains( expected, status );
            Assert.DoesNotContain( "unsaved", status );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <summary>
    /// A desktop read that fails in a way the actions did not expect says so in the selected language alone, with the exception's own text in
    /// the error output rather than on screen, and both actions stay usable.
    /// </summary>
    [AvaloniaTheory]
    [InlineData( false, "The shortcut could not be read or applied." )]
    [InlineData( true, "无法读取或应用快捷键。" )]
    public void AReadThatFailsUnexpectedlySaysSoInItsLanguageAndLogsTheDetail( bool chinese, string expected )
    {
        var text = chinese ? SimplifiedChineseEditorTests.Text( ) : ConfiguratorText.English;
        var actions = new ShortcutSettingsActions( text.Background, _ => Task.FromException<ShortcutSetup>( new NotSupportedException( "portal gone" ) ),
            ( ) => "<Super>g", ( ) => Task.FromResult<string?>( null ) );
        var window = new Window { Content = actions.View, Width = 800, Height = 400 };
        var log = new StringWriter( );
        var errors = Console.Error;
        Console.SetError( log );
        window.Show( );
        try
        {
            var read = AboutWindowTests.Find<Button>( window, ShortcutSettingsActions.ReadName );
            AboutWindowTests.Click( read );
            Dispatcher.UIThread.RunJobs( );

            Assert.Equal( expected, AboutWindowTests.Find<TextBlock>( window, ShortcutSettingsActions.StatusName ).Text );
            Assert.Contains( "portal gone", log.ToString( ), StringComparison.Ordinal );
            Assert.True( read.IsEffectivelyEnabled );
        }
        finally
        {
            Console.SetError( errors );
            window.Close( );
        }
    }
}
