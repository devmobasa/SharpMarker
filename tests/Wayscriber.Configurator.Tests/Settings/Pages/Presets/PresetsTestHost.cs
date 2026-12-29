using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Services.Diagnostics;
using Wayscriber.Services.Integration;
using Wayscriber.Services.Styles;

namespace Wayscriber.Configurator.Tests;

/// <summary>
/// A Settings window over temporary files with the Presets &amp; colours page showing: the settings document, the style library document
/// and the stores they use, which a test may also write to as another program would.
/// </summary>
internal sealed class PresetsTestHost
{
    private PresetsTestHost( EditorWindow window, ConfigurationDocument document, StyleLibraryDocument styles, StyleLibraryStore store, AppPaths paths )
    {
        Window = window;
        Document = document;
        Styles = styles;
        Store = store;
        Paths = paths;
    }

    internal EditorWindow Window { get; }

    internal ConfigurationDocument Document { get; }

    internal StyleLibraryDocument Styles { get; }

    internal StyleLibraryStore Store { get; }

    internal AppPaths Paths { get; }

    internal StyleLibrary Library => Styles.Library;

    /// <summary>A library with a Pen slot at 2 and a Highlighter slot at 4 (counting from one), and the built-in palette and preset.</summary>
    internal static StyleLibrary Seeded( ) => StyleLibrary.BuiltIns with
    {
        Slots =
        [
            null,
            Slot( Tool.Pen, new Rgba( 255, 64, 64 ), 6, 1 ),
            null,
            Slot( Tool.Highlighter, new Rgba( 255, 230, 70 ), 18, 0.35f ),
            null
        ]
    };

    internal static PresetSlot Slot( Tool tool, Rgba color, float width, float opacity ) =>
        new( tool, new Style( color, width, null, opacity, LineCap.Round, LineJoin.Round ), new TextStyle( "Sans", 20 ) );

    /// <summary>Runs <paramref name="test"/> against a window whose style library file holds <paramref name="seed"/>, or nothing.</summary>
    internal static async Task Run( Func<PresetsTestHost, Task> test, StyleLibrary? seed = null, string? section = null, string? search = null,
        string? rawStyles = null, ConfiguratorText? text = null, ConfiguratorLanguages? languages = null, AppConfig? initialConfig = null,
        Func<int, bool>? containsInterfaceGlyph = null, Func<string>? launcher = null,
        Func<CancellationToken, Task<Wayscriber.Services.Integration.ShortcutSetup>>? detectShortcut = null, FileOperations? styleFiles = null )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-presets-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new StyleLibraryStore( paths.Styles, styleFiles );
            if ( seed is not null )
            {
                Directory.CreateDirectory( Path.GetDirectoryName( paths.Styles )! );
                Assert.True( store.Save( seed ).Success );
            }

            if ( rawStyles is not null )
            {
                Directory.CreateDirectory( Path.GetDirectoryName( paths.Styles )! );
                File.WriteAllText( paths.Styles, rawStyles );
            }

            if ( initialConfig is not null )
            {
                Assert.True( new ConfigurationStore( paths ).Save( initialConfig ).Success );
            }

            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var styles = new StyleLibraryDocument( store );
            await styles.LoadAsync( );
            var integrationSetup = new IntegrationSetup( paths, root.FullName, Path.Combine( root.FullName, "no-systemctl" ) );
            var window = new EditorWindow( document, text ?? ConfiguratorText.English, languages ?? ConfiguratorLanguages.Shipped,
                section: section, search: search, styles: styles, containsInterfaceGlyph: containsInterfaceGlyph,
                launcher: launcher ?? (( ) => "wayscriber"), detectShortcut: detectShortcut, integrationSetup: integrationSetup )
            {
                DiagnosticsSource = static _ => Task.FromResult<DoctorReport?>( null )
            };

            window.Show( );
            window.UpdateLayout( );
            var host = new PresetsTestHost( window, document, styles, store, paths );
            if ( section is null && search is null )
            {
                EditorTests.SelectSection( window, ConfiguratorSections.Presets );
            }

            try
            {
                await test( host );
            }
            finally
            {
                await document.ReloadAsync( discard: true );
                await styles.ReloadAsync( discard: true );
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    internal T Find<T>( string name ) where T : Control => AboutWindowTests.Find<T>( Window, name );

    internal void Click( string name )
    {
        if ( name == KeybindingNames.ResetAll )
        {
            KeybindingMenuTestActions.ResetAll( Window );

            return;
        }

        AboutWindowTests.Click( Find<Button>( name ) );
    }

    internal void Type( string name, string text ) => SettingsWindowTests.Type( Find<TextBox>( name ), text );

    internal void TypeColor( string name, string hex ) => SettingsWindowTests.Type( Find<ColorField>( name ).HexBox, hex );

    internal string Text( string name ) => Find<TextBlock>( name ).Text ?? "";

    internal bool Exists( string name ) => Window
        .GetVisualDescendants( )
        .OfType<Control>( )
        .Concat( Window.GetLogicalDescendants( ).OfType<Control>( ) )
        .Any( control => control.Name == name );

    internal bool Showing( string name ) => Find<Control>( name ).IsEffectivelyVisible;

    /// <summary>Waits for the whole save or read before inspecting its result or taking the next action on rebuilt controls.</summary>
    internal Task UntilIdleAsync( Func<bool> condition ) => UntilAsync( ( ) => EditorTests.Sections( Window ).IsEnabled && condition( ) );

    /// <summary>Waits until a condition holds, for the save and reload that run on worker threads, then lets the window catch up.</summary>
    internal static async Task UntilAsync( Func<bool> condition )
    {
        for ( var attempt = 0; attempt < 200 && !condition( ); attempt++ )
        {
            await Task.Delay( 10, TestContext.Current.CancellationToken );
            Avalonia.Threading.Dispatcher.UIThread.RunJobs( );
        }

        Assert.True( condition( ) );
        await AboutWindowTests.Settle( );
    }

    internal ImmutableArray<Rgba> Colors( int palette ) => Library.Palettes[palette].Colors;
}
