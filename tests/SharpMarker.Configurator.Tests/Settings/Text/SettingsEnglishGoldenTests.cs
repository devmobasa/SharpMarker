using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

/// <summary>English output captured before Phase 4 extraction, using the pre-extraction window and search APIs.</summary>
public sealed partial class SettingsEnglishGoldenTests
{
    [AvaloniaFact]
    [Trait( "Category", "Linux" )]
    public async Task SettingsEnglishRemainsUnchanged( )
    {
        var rows = new StringBuilder( );
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            // The Diagnostics page is captured while it collects, so the text never depends on whether a read ends before the capture.
            window.DiagnosticsSource = _ => new TaskCompletionSource<DoctorReport?>( ).Task;
            var sections = EditorTests.Sections( window ).Items.OfType<ListBoxItem>( )
                .Select( item => item.Tag )
                .OfType<string>( )
                .ToArray( );

            // A page in tabs is captured a tab at a time, and the Overlay page once more with the status bar's look unfolded.
            foreach ( var section in sections )
            {
                EditorTests.SelectSection( window, section );
                var hostStatus = await HostServiceStatus( window, section );
                if ( section == ConfiguratorSections.WhatsNew )
                {
                    hostStatus = ConfiguratorText.English.WhatsNew.Version( BuildInfo.Parse( CompanionLaunch.OwnBuild ).Version );
                }

                EditorTests.ForEachTab( window, section,
                    tab => Capture( rows, tab is null ? section : section + " " + tab, window, paths.StateDirectory, hostStatus ) );
            }

            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, StatusBarNames.PaddingKey );
            Capture( rows, "overlay status look", window, paths.StateDirectory );

            Search( rows, document.Config );
            await Editors( rows, window, paths.StateDirectory );
            await Footer( rows, window, document, paths );
        } );

        await About( rows );
        await AdditionalStates( rows );
        await Pickers( rows );
        Verify( rows.ToString( ) );
    }

    private static void Search( StringBuilder rows, AppConfig config )
    {
        foreach ( var query in new[] { "language", "halo", "pen", "layout", "board", "pdf", "save", "" } )
        {
            foreach ( var group in SettingsSearch.Find( config, query, text: ConfiguratorText.English ) )
            {
                foreach ( var result in group.Results )
                {
                    rows.AppendLine( $"Search {query} | {group.Title} | {result.Kind} | {result.Key} | {result.Label} | {result.Description}".TrimEnd( ) );
                }
            }
        }

        foreach ( var result in SettingsSearch.Index( config, text: ConfiguratorText.English ) )
        {
            rows.AppendLine( $"Index | {result.Section} | {result.Kind} | {result.Key} | {result.Label} | {result.Description}".TrimEnd( ) );
        }

        foreach ( var pair in ConfiguratorText.English.Choices.Values.OrderBy( pair => pair.Key, StringComparer.Ordinal ) )
        {
            rows.AppendLine( $"Choice | {pair.Key} | {pair.Value}".TrimEnd( ) );
        }
    }

    private static async Task Editors( StringBuilder rows, EditorWindow window, string root )
    {
        EditorTests.SelectSection( window, "renderProfiles" );
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_add" ) );
        Capture( rows, "Profile editor", window, root );
        var id = AboutWindowTests.Find<TextBox>( window, "profile_0_id" );
        var valid = id.Text!;
        SettingsWindowTests.Type( id, "print" );
        Capture( rows, "Invalid profile", window, root );

        // A draft with a problem stays unsaved, which the later states would all show.
        SettingsWindowTests.Type( id, valid );

        EditorTests.SelectSection( window, ConfiguratorSections.Boards );
        Capture( rows, "Board editor", window, root );

        EditorTests.SelectSection( window, ConfiguratorSections.Presets );
        Capture( rows, "Preset editor", window, root );

        EditorTests.OpenSetting( window, SettingsCatalogNames.Toolbar, ToolbarLayoutSettings.ItemsKey );
        Capture( rows, "Toolbar editor", window, root );
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.ResetAll ) );
        Capture( rows, "Reset prompt", window, root );
        await Task.CompletedTask;
    }

    private static async Task Footer( StringBuilder rows, EditorWindow window, ConfigurationDocument document, AppPaths paths )
    {
        document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
        Capture( rows, "Unsaved", window, paths.StateDirectory );
        Assert.True( await document.SaveAsync( ) );
        Capture( rows, "Saved", window, paths.StateDirectory );
        document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 19 } } );
        Assert.True( new ConfigurationStore( paths ).Save( new AppConfig( ) ).Success );
        Assert.False( await document.SaveAsync( ) );
        Capture( rows, "Save conflict", window, paths.StateDirectory );
        window.Close( );
        Capture( rows, "Close prompt", window, paths.StateDirectory );
        Assert.True( await document.SaveAsync( overwrite: true ) );
    }

    private static async Task About( StringBuilder rows )
    {
        var window = new AboutWindow( BuildInfo.Parse( "1.2.3+0123456789abcdef0123456789abcdef01234567" ),
            _ => Task.CompletedTask, TimeSpan.FromMinutes( 1 ), ConfiguratorText.English );
        window.Show( );
        try
        {
            Capture( rows, "About", window, "" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, AboutNames.CopyDetails ) );
            await Dispatcher.UIThread.InvokeAsync( ( ) => { } );
            Capture( rows, "About copied", window, "" );
        }
        finally
        {
            window.Close( );
        }
    }

    /// <param name="hostText">A text whose value depends on the machine the test runs on; it is captured as <see cref="HostText"/>.</param>
    internal static void Capture( StringBuilder rows, string scope, Window window, string root, string? hostText = null )
    {
        PrepareFrame( window );
        var values = new HashSet<string>( StringComparer.Ordinal ) { "Title | " + window.Title };
        foreach ( var control in window.GetVisualDescendants( ).OfType<Control>( ) )
        {
            if ( !control.IsEffectivelyVisible )
            {
                continue;
            }

            Add( values, "Text", HideHostText( CaptureText( control ), hostText ) );
            Add( values, "Content", control is ContentControl { Content: string content } ? content : null );
            Add( values, "Placeholder", control is TextBox box ? box.PlaceholderText : null );
            Add( values, "Tooltip", ToolTip.GetTip( control ) as string );
            Add( values, "Name", AutomationProperties.GetName( control ) );
            Add( values, "Help", AutomationProperties.GetHelpText( control ) );
        }

        foreach ( var value in values.Order( StringComparer.Ordinal ) )
        {
            var normalized = root.Length > 0 ? value.Replace( root, "<config>", StringComparison.Ordinal ) : value;
            rows.AppendLine( (scope + " | " + normalized).TrimEnd( ) );
        }
    }

    private static string? CaptureText( Control control )
    {
        if ( control is not TextBlock text )
        {
            return null;
        }

        if ( control.Name?.EndsWith( "_example", StringComparison.Ordinal ) == true && text.Text is { } example )
        {
            return Regex.Replace( example, @"\d{4}-\d{2}-\d{2}_\d{6}", "<date>_<time>", RegexOptions.CultureInvariant );
        }

        return text.Text;
    }

    private static string? HideHostText( string? value, string? hostText ) => hostText is not null && value == hostText ? HostText : value;

    private static void PrepareFrame( Window window )
    {
        window.UpdateLayout( );
        // Accessible image descriptions come from the frame, so capture after pending render callbacks.
        Dispatcher.UIThread.RunJobs( DispatcherPriority.Render );
    }

    private static void Add( HashSet<string> values, string kind, string? value )
    {
        if ( !string.IsNullOrWhiteSpace( value ) )
        {
            values.Add( kind + " | " + value.Replace( "\r", "", StringComparison.Ordinal ).Replace( "\n", " / ", StringComparison.Ordinal ).TrimEnd( ) );
        }
    }

    private static void Verify( string actual, [CallerFilePath] string source = "" )
    {
        var path = Path.ChangeExtension( source, ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( Path.ChangeExtension( source, ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
