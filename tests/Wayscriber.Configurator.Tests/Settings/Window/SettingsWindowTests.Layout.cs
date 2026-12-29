using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Wayscriber.Config;
using Wayscriber.Services.Diagnostics;
using Wayscriber.Services.Integration;

namespace Wayscriber.Configurator.Tests;

public sealed partial class SettingsWindowTests
{
    /// <summary>
    /// At the window's minimum size the notice's choices wrap instead of running past its right edge: when closing with edits,
    /// after a save meets a file that changed on disk, and with both at once.
    /// </summary>
    [AvaloniaTheory]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public async Task NoticeChoicesStayInsideTheWindowAtItsMinimumSize( bool closing, bool conflict )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-narrow-notice-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            if ( conflict )
            {
                Assert.True( new ConfigurationStore( paths ).Save( new AppConfig( ) with { Drawing = new DrawingConfig( ) with { DefaultThickness = 12 } } )
                    .Success );

                Assert.False( await document.SaveAsync( ) );
            }

            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            window.Show( );
            if ( closing )
            {
                window.Close( );
            }

            window.UpdateLayout( );
            var actions = NoticeAndSaveBarButtons( window );
            Assert.Equal( closing, actions.Any( button => Equals( button.Content, "Save and close" ) ) );
            Assert.Equal( conflict, actions.Any( button => Equals( button.Content, "Replace the file with my version" ) ) );
            var inside = new Rect( window.Bounds.Size );
            foreach ( var button in actions )
            {
                var bounds = new Rect( button.TranslatePoint( default, window )!.Value, button.Bounds.Size );
                Assert.True( inside.Contains( bounds ), $"{button.Content} at {bounds} leaves the {inside.Size} window." );
            }

            window.Close( );
            Assert.Single( NoticeAndSaveBarButtons( window ), button => Equals( button.Content, "Discard and close" ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.DiscardAndClose ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>The visible buttons outside the scrolling page, such as the notice's choices, the save bar's actions and About.</summary>
    private static Button[] NoticeAndSaveBarButtons( Window window )
    {
        var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage );

        return
        [
            .. window
                .GetVisualDescendants( )
                .OfType<Button>( )
                .Where( button => button.IsEffectivelyVisible && !page.IsVisualAncestorOf( button ) )
        ];
    }

    private static void AssertSaved( Window window )
    {
        Assert.Equal( ConfiguratorText.English.Editor.Saved, AboutWindowTests.Find<TextBlock>( window, EditorNames.SaveState )
            .Text );

        Assert.False( AboutWindowTests.Find<Button>( window, EditorNames.Save )
            .IsVisible );

        Assert.False( AboutWindowTests.Find<Button>( window, EditorNames.Discard )
            .IsVisible );

        Assert.True( AboutWindowTests.Find<Button>( window, EditorNames.Reload )
            .IsVisible );
    }

    private static void AssertUnsaved( Window window )
    {
        Assert.Equal( ConfiguratorText.English.Editor.Unsaved, AboutWindowTests.Find<TextBlock>( window, EditorNames.SaveState )
            .Text );

        Assert.True( AboutWindowTests.Find<Button>( window, EditorNames.Save )
            .IsEffectivelyVisible );

        Assert.True( AboutWindowTests.Find<Button>( window, EditorNames.Discard )
            .IsEffectivelyVisible );

        Assert.False( AboutWindowTests.Find<Button>( window, EditorNames.Reload )
            .IsVisible );
    }

    private static async Task Until( Func<bool> condition )
    {
        for ( var attempt = 0; attempt < 200 && !condition( ); attempt++ )
        {
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        Assert.True( condition( ) );
    }

    private static string[] Headings( ListBox sections ) =>
    [
        .. sections
            .Items.OfType<ListBoxItem>( )
            .Where( item => item.Tag is null )
            .Select( item => AutomationProperties.GetName( item )! )
    ];

    private static ListBoxItem Item( ListBox sections, string section ) =>
        sections
            .Items.OfType<ListBoxItem>( )
            .Single( item => Equals( item.Tag, section ) );

    private static string? PageTitle( Window window ) => AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text;

    private static string? Focused( Window window ) => (window.FocusManager!.GetFocusedElement( ) as Control)?.Name;

    private static string[] VisibleRows( Window window ) =>
    [
        .. window
            .GetVisualDescendants( )
            .OfType<Border>( )
            .Where( row => row.Name?.StartsWith( KeybindingNames.Row, StringComparison.Ordinal ) == true && row.IsEffectivelyVisible )
            .Select( row => row.Name! )
    ];

    private static string[] Rows( IEnumerable<CommandSpecification> commands ) =>
    [
        .. commands
            .Select( command => KeybindingNames.Row +
                                command
                                    .Id.Value.Replace( '.', '_' )
                                    .Replace( '-', '_' ) )
            .Order( )
    ];

    /// <summary>Sets a text box's text and runs the dispatcher, which delivers the text box's change notification.</summary>
    internal static void Type( TextBox box, string text )
    {
        box.Text = text;
        Dispatcher.UIThread.RunJobs( );
    }

    /// <summary>
    /// Lets the dispatcher finish the frame. The status, markers and counts follow the first edit of a frame at once and the edits after it at
    /// the frame's end, so a test that edits twice without the dispatcher running in between ends the frame before reading them.
    /// </summary>
    internal static void EndFrame( ) => Dispatcher.UIThread.RunJobs( );

    private static Border Ring( ListBoxItem item ) => item
        .GetVisualDescendants( )
        .OfType<Border>( )
        .Single( part => part.Name == "PART_FocusRing" );

    internal static Task With( Func<EditorWindow, ConfigurationDocument, AppPaths, Task> test, string? section = null, string? search = null,
        UiLanguageEnvironment? languageEnvironment = null, ConfiguratorLanguages? languages = null,
        ConfiguratorFieldTarget? field = null, bool minimum = false ) =>
        WithText( ConfiguratorText.English, test, section, search, languageEnvironment, languages, field, minimum );

    internal static async Task WithText( ConfiguratorText text, Func<EditorWindow, ConfigurationDocument, AppPaths, Task> test,
        string? section = null, string? search = null, UiLanguageEnvironment? languageEnvironment = null,
        ConfiguratorLanguages? languages = null, ConfiguratorFieldTarget? field = null, bool minimum = false, bool loading = false )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-settings-window-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            if ( !loading )
            {
                await document.LoadAsync( );
            }

            var integrationSetup = new IntegrationSetup( paths, root.FullName, Path.Combine( root.FullName, "no-systemctl" ) );
            var window = new EditorWindow( document, text, languages ?? ConfiguratorLanguages.Shipped,
                section: section, search: search, languageEnvironment: languageEnvironment, field: field,
                integrationSetup: integrationSetup )
            {
                IsEnabled = !loading,
                DiagnosticsSource = static _ => Task.FromResult<DoctorReport?>( null )
            };

            // A spotlight that never moves on its own: a test sees it until input ends it, and advances its own clock to see it fade.
            ManualSpotlightClock.Attach( window );

            if ( minimum )
            {
                window.Width = window.MinWidth;
                window.Height = window.MinHeight;
            }

            window.Show( );
            window.UpdateLayout( );
            try
            {
                await test( window, document, paths );
            }
            finally
            {
                SettingsProfile.Abandon( window );
                Assert.False( window.IsVisible );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }
}
