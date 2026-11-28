using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The application opens Settings before its documents load and builds it once they have: one build whether or not the saved language
/// differs from the guessed one, and only the shown page; another page is built when it first shows. The loaded file is what the window
/// then shows, in the file's language, with nothing to save.
/// </summary>
public sealed class SettingsStartupTests
{
    private const string FilenameTemplate = "filenameTemplate";

    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds( 30 );

    [AvaloniaTheory]
    [InlineData( UiLanguageNames.English )]
    [InlineData( UiLanguageNames.SimplifiedChinese )]
    public async Task OpeningBuildsTheShownPageOnceTheDocumentsHaveLoaded( string saved )
    {
        var made = new HashSet<AvaloniaObject>( );
        using var watch = TextBox.TextProperty.Changed.Subscribe( new ControlsGivenText( made ) );

        await WithSaved( new AppConfig { Ui = new UiConfig { Language = saved } }, async ( document, window ) =>
        {
            Assert.Equal( 0, window.Builds );

            await AcceptLoadedAsync( document, window );

            Assert.Equal( 1, window.Builds );
            Assert.Equal( ConfiguratorLanguages.Shipped.Resolve( saved, new( ) ).Editor.WindowTitle, window.Title );
            var madeBefore = made.ToHashSet( );

            EditorTests.SelectSection( window, SettingsCatalogNames.Capture );

            // A page's text boxes are made, and given their text, when it first shows: none of Capture's was made by the build at load.
            var box = AboutWindowTests.Find<TextBox>( window, FieldNames.Of( SettingsCatalogNames.Capture, FilenameTemplate ) );
            Assert.Contains( box, made );
            Assert.DoesNotContain( box, madeBefore );
            Assert.Equal( 1, window.Builds );
        } );
    }

    /// <summary>
    /// A launch without a language guesses one before the file loads. When the file names another, the window switches to it with the
    /// loaded values and nothing to save. A page shown before the load holds the defaults, which could come back two ways: the switch
    /// carrying what the window showed over to the new language, as it carries a person's unsaved text, and the reports its text boxes owe,
    /// which run here after the load replaced the document and before the window takes it.
    /// </summary>
    [AvaloniaFact]
    public async Task ASavedLanguageOtherThanTheGuessedOneOpensWithTheLoadedValuesAndNothingToSave( )
    {
        const string Loaded = "loaded_%Y";
        var saved = new AppConfig
        {
            Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese },
            Capture = new CaptureConfig { FilenameTemplate = Loaded }
        };

        await WithSaved( saved, async ( document, window ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Capture );
            await LoadWhileTheDispatcherWaitsAsync( document );

            Dispatcher.UIThread.RunJobs( );
            window.AcceptLoaded( ConfiguratorLanguages.Shipped.Resolve( document.Config.Ui.Language, new( ) ) );
            window.IsEnabled = true;
            Dispatcher.UIThread.RunJobs( );

            var chinese = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
            Assert.Equal( chinese.Editor.WindowTitle, window.Title );
            Assert.Equal( Loaded, AboutWindowTests.Find<TextBox>( window, FieldNames.Of( SettingsCatalogNames.Capture, FilenameTemplate ) ).Text );
            Assert.Equal( Loaded, document.Config.Capture.FilenameTemplate );
            Assert.False( document.Dirty );
        } );
    }

    /// <summary>
    /// Avalonia reports a text box's text a moment after code sets it, so an editor a rebuild replaced can report its text after the
    /// rebuild: the editors of a page shown before the load report the defaults they were made with after the window took the loaded file.
    /// What an editor made for content the document no longer holds reports edits nothing, and the loaded value stays.
    /// </summary>
    [AvaloniaFact]
    public async Task AnEditorBuiltBeforeTheLoadCannotWriteItsDefaultOverTheLoadedValue( )
    {
        const string Loaded = "loaded_%Y";

        await WithSaved( new AppConfig { Capture = new CaptureConfig { FilenameTemplate = Loaded } }, async ( document, window ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Capture );
            await LoadWhileTheDispatcherWaitsAsync( document );

            window.AcceptLoaded( ConfiguratorText.English );
            Dispatcher.UIThread.RunJobs( );

            Assert.Equal( Loaded, document.Config.Capture.FilenameTemplate );
            Assert.Equal( Loaded, AboutWindowTests.Find<TextBox>( window, FieldNames.Of( SettingsCatalogNames.Capture, FilenameTemplate ) ).Text );
            Assert.False( document.Dirty );
        } );
    }

    /// <summary>
    /// Loads the document while the dispatcher waits: the reports the window's text boxes owe stay queued until the test runs the
    /// dispatcher, so it chooses whether they run before or after the window takes the loaded file.
    /// </summary>
    private static async Task LoadWhileTheDispatcherWaitsAsync( ConfigurationDocument document )
    {
        var load = document.LoadAsync( );
        Assert.True( SpinWait.SpinUntil( ( ) => load.IsCompleted, LoadTimeout ) );
        await load;
    }

    /// <summary>The documents have loaded: the window takes the file's language, as the application resolves it without a launch language.</summary>
    private static async Task AcceptLoadedAsync( ConfigurationDocument document, EditorWindow window )
    {
        await document.LoadAsync( );
        window.AcceptLoaded( ConfiguratorLanguages.Shipped.Resolve( document.Config.Ui.Language, new( ) ) );
        window.IsEnabled = true;
    }

    /// <summary>
    /// Saves a configuration to a temporary folder and opens Settings over it as the application does: in English, on the Drawing page,
    /// disabled, before the document loads.
    /// </summary>
    private static async Task WithSaved( AppConfig saved, Func<ConfigurationDocument, EditorWindow, Task> test )
    {
        var root = Directory.CreateTempSubdirectory( "sm-settings-startup-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Assert.True( new ConfigurationStore( paths ).Save( saved ).Success );
            var document = new ConfigurationDocument( new( paths ) );
            var window = new EditorWindow( document, ConfiguratorText.English, section: SettingsCatalogNames.Drawing ) { IsEnabled = false };
            window.Show( );
            try
            {
                await test( document, window );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>
    /// Collects every control whose text is set, as Avalonia reports it for each one, shown or not (text blocks share the property): a text
    /// box built with a page is given its setting's text as it is made, so it is collected when its page is built.
    /// </summary>
    private sealed class ControlsGivenText( HashSet<AvaloniaObject> made ) : IObserver<AvaloniaPropertyChangedEventArgs<string?>>
    {
        public void OnNext( AvaloniaPropertyChangedEventArgs<string?> change ) => made.Add( change.Sender );

        public void OnCompleted( )
        {
        }

        public void OnError( Exception error )
        {
        }
    }
}
