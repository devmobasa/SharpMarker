using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// One save at a time, through one gate. While a save is being written nothing re-enables Save, and discarding, closing or overwriting
/// waits; the close question goes once nothing is left to save; and a discard of the style library never applies a language the settings
/// have not saved.
/// </summary>
public sealed class SaveSessionTests
{
    [AvaloniaFact]
    public async Task CopyingThePathWhileSavingKeepsSaveOffAndStartsNoSecondSave( )
    {
        await WithHeldWrites( async ( window, document, held ) =>
        {
            EditFontSize( window );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.Save ) );
            await held.Started;

            AboutWindowTests.Click( Find<Button>( window, EditorNames.CopyPath ) );
            await AboutWindowTests.Settle( );

            Assert.False( Find<Button>( window, EditorNames.Save ).IsEnabled );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.Save ) );
            held.Release( );
            await PresetsTestHost.UntilAsync( ( ) => !document.Dirty && IsEditing( window ) );
            Assert.Equal( 1, held.Writes );
        } );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AskingToCloseAndContinuingToEditWhileSavingKeepsSaveOff( )
    {
        await WithHeldWrites( async ( window, document, held ) =>
        {
            EditFontSize( window );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.Save ) );
            await held.Started;

            window.Close( );
            Assert.True( Find<Button>( window, EditorNames.ContinueEditing ).IsEffectivelyVisible );
            Assert.False( Find<Button>( window, EditorNames.Save ).IsEnabled );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.ContinueEditing ) );

            Assert.False( Find<Button>( window, EditorNames.Save ).IsEnabled );
            held.Release( );
            await PresetsTestHost.UntilAsync( ( ) => !document.Dirty && IsEditing( window ) );
            Assert.False( Find<Button>( window, EditorNames.ContinueEditing ).IsEffectivelyVisible );
        } );
    }

    [AvaloniaFact]
    public async Task ClosingWhileSavingClosesTheWindowOnceTheSaveLeavesNothingUnsaved( )
    {
        await WithHeldWrites( async ( window, document, held ) =>
        {
            EditFontSize( window );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.Save ) );
            await held.Started;

            window.Close( );
            Assert.True( window.IsVisible );
            Assert.True( Find<Button>( window, EditorNames.ContinueEditing ).IsEffectivelyVisible );

            held.Release( );
            await PresetsTestHost.UntilAsync( ( ) => !window.IsVisible );
            Assert.False( document.Dirty );
            Assert.Equal( LocalNames.FontSize, new ConfigurationStore( held.Paths ).Load( ).Config.Drawing.FontSize );
        } );
    }

    [AvaloniaFact]
    public async Task DiscardingClosingAndOverwritingWaitWhileSaving( )
    {
        await WithHeldWrites( async ( window, document, held ) =>
        {
            EditFontSize( window );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.Save ) );
            await held.Started;
            window.Close( );

            Assert.False( Find<Button>( window, EditorNames.DiscardAndClose ).IsEnabled );
            Assert.False( Find<Button>( window, EditorNames.SaveAndClose ).IsEnabled );
            Assert.False( Find<Button>( window, EditorNames.Discard ).IsEnabled );
            Assert.False( Find<Button>( window, EditorNames.Conflict + EditorNames.ReplaceSuffix ).IsEffectivelyEnabled );
            Assert.False( Find<Button>( window, EditorNames.Conflict + EditorNames.DiscardSuffix ).IsEffectivelyEnabled );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.DiscardAndClose ) );

            Assert.True( window.IsVisible );
            held.Release( );
            await PresetsTestHost.UntilAsync( ( ) => !document.Dirty && IsEditing( window ) );
            Assert.Equal( LocalNames.FontSize, new ConfigurationStore( held.Paths ).Load( ).Config.Drawing.FontSize );
        } );
    }

    /// <summary>
    /// A reload in flight keeps Reload, Discard and the pages off until its read ends, so a second click reads nothing more, and the focus
    /// stays on Reload.
    /// </summary>
    [AvaloniaFact]
    public async Task ReloadingKeepsTheSaveBarOffAndASecondClickReadsNothingMore( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-save-session-read-" );
        using var held = new HeldReads( );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Assert.True( new ConfigurationStore( paths ).Save( new AppConfig( ) ).Success );
            var document = new ConfigurationDocument( new ConfigurationStore( paths, files: held.Files ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, ConfiguratorText.English, section: SettingsCatalogNames.Drawing );
            window.Show( );
            window.UpdateLayout( );
            try
            {
                await ReloadTwice( window, document, held );
            }
            finally
            {
                held.Release( );
                await PresetsTestHost.UntilAsync( ( ) => IsEditing( window ) );
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>A reload that fails in a way the window did not expect says so in the status line, and the save bar is usable again.</summary>
    [AvaloniaFact]
    public async Task AReloadThatFailsUnexpectedlySaysSoAndKeepsTheWindow( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-save-session-read-failure-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Assert.True( new ConfigurationStore( paths ).Save( new AppConfig( ) ).Success );
            var failing = false;
            var durable = FileOperations.Durable;
            var files = durable with
            {
                ReadRegular = ( path, limit ) =>
                {
                    if ( failing )
                    {
                        throw new NotSupportedException( "disk gone" );
                    }

                    return durable.ReadRegular( path, limit );
                }
            };

            var document = new ConfigurationDocument( new ConfigurationStore( paths, files: files ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, ConfiguratorText.English, section: SettingsCatalogNames.Drawing );
            window.Show( );
            try
            {
                failing = true;
                AboutWindowTests.Click( Find<Button>( window, EditorNames.Reload ) );
                await PresetsTestHost.UntilAsync(
                    ( ) => IsEditing( window ) && Find<TextBlock>( window, EditorNames.SaveDetail ).Text == LocalNames.ReadFailure );

                Assert.True( window.IsVisible );
                Assert.True( Find<Button>( window, EditorNames.Reload ).IsEnabled );
                Assert.True( IsEditing( window ) );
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

    private static async Task ReloadTwice( EditorWindow window, ConfigurationDocument document, HeldReads held )
    {
        var reload = Find<Button>( window, EditorNames.Reload );
        var loads = document.Loads;
        Assert.True( reload.Focus( ) );

        held.Hold( );
        AboutWindowTests.Click( reload );
        await held.Started;

        Assert.False( reload.IsEnabled );
        Assert.False( Find<Button>( window, EditorNames.Discard ).IsEnabled );
        Assert.False( IsEditing( window ) );
        AboutWindowTests.Click( reload );

        held.Release( );
        await PresetsTestHost.UntilAsync( ( ) => IsEditing( window ) && reload.IsEnabled );
        await AboutWindowTests.Settle( );

        Assert.Equal( loads + 1, document.Loads );
        Assert.True( reload.IsFocused, FocusReport( window ) );
    }

    /// <summary>What holds the focus instead of Reload, so a rare failure on a loaded machine says what took it.</summary>
    private static string FocusReport( EditorWindow window ) =>
        $"Focused: {(window.FocusManager?.GetFocusedElement( ) as Control)?.Name ?? "nothing"}; window active: {window.IsActive}";

    [AvaloniaFact]
    public async Task SavingEverythingWithCtrlSTakesTheCloseQuestionBack( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            EditFontSize( window );
            window.Close( );
            Assert.True( Find<Button>( window, EditorNames.ContinueEditing ).IsEffectivelyVisible );

            window.KeyPress( Key.S, RawInputModifiers.Control, PhysicalKey.S, "s" );
            await PresetsTestHost.UntilAsync( ( ) => !document.Dirty && IsEditing( window ) );

            Assert.True( window.IsVisible );
            Assert.False( Find<Button>( window, EditorNames.ContinueEditing ).IsEffectivelyVisible );
            Assert.False( Find<TextBlock>( window, EditorNames.SaveNotice ).IsEffectivelyVisible );
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaFact]
    public async Task DiscardingTheStyleLibraryKeepsTheLanguageTheSettingsHaveNotSaved( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Pending palette" );
            File.AppendAllText( host.Paths.Styles, " " );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );

            host.Document.Update( config => config with { Ui = config.Ui with { Language = UiLanguageNames.SimplifiedChinese } } );
            host.Click( EditorNames.StylesConflict + EditorNames.DiscardSuffix );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty );

            Assert.True( host.Document.Dirty );
            Assert.Equal( ConfiguratorText.English.Editor.WindowTitle, host.Window.Title );
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task SaveAndCloseWithAStyleProblemSavesTheSettingsAndStaysOpen( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var styles = File.ReadAllBytes( host.Paths.Styles );
            host.Document.Update( current => current with { Drawing = current.Drawing with { FontSize = LocalNames.FontSize } } );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "" );
            host.Window.Close( );

            host.Click( EditorNames.SaveAndClose );
            await host.UntilIdleAsync( ( ) => !host.Document.Dirty );

            Assert.True( host.Window.IsVisible );
            Assert.True( host.Styles.Dirty );
            Assert.Equal( styles, File.ReadAllBytes( host.Paths.Styles ) );
            Assert.Equal( LocalNames.FontSize, new ConfigurationStore( host.Paths ).Load( ).Config.Drawing.FontSize );
        }, PresetsTestHost.Seeded( ), initialConfig: new AppConfig( ) );
    }

    private static T Find<T>( Window window, string name ) where T : Control => AboutWindowTests.Find<T>( window, name );

    private static void EditFontSize( Window window ) =>
        Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, LocalNames.FontSizeKey ) ).Value = LocalNames.FontSize;

    /// <summary>Whether the save bar is back to editing: the section list, which a save disables, takes input again.</summary>
    private static bool IsEditing( Window window ) => Find<ListBox>( window, EditorNames.SettingsSections ).IsEnabled;

    /// <summary>A Settings window whose settings file writes wait until the test releases them, so a save stays in flight.</summary>
    private static async Task WithHeldWrites( Func<EditorWindow, ConfigurationDocument, HeldWrites, Task> test )
    {
        var root = Directory.CreateTempSubdirectory( "sm-save-session-" );
        using var held = new HeldWrites( new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName ) );
        try
        {
            var document = new ConfigurationDocument( new ConfigurationStore( held.Paths, files: held.Files ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, ConfiguratorText.English, section: SettingsCatalogNames.Drawing );
            window.Show( );
            window.UpdateLayout( );
            try
            {
                await test( window, document, held );
            }
            finally
            {
                held.Release( );
                await PresetsTestHost.UntilAsync( ( ) => IsEditing( window ) );
                await document.ReloadAsync( discard: true );
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    private sealed class HeldWrites : IDisposable
    {
        private readonly ManualResetEventSlim _release = new( );

        private readonly TaskCompletionSource _started = new( TaskCreationOptions.RunContinuationsAsynchronously );

        private int _writes;

        internal HeldWrites( AppPaths paths )
        {
            Paths = paths;
            var durable = FileOperations.Durable;
            Files = durable with
            {
                WriteNewFile = ( path, write ) =>
                {
                    Interlocked.Increment( ref _writes );
                    _started.TrySetResult( );
                    Assert.True( _release.Wait( LocalNames.HoldLimit ) );
                    durable.WriteNewFile( path, write );
                }
            };
        }

        internal AppPaths Paths { get; }

        internal FileOperations Files { get; }

        internal Task Started => _started.Task;

        internal int Writes => Volatile.Read( ref _writes );

        internal void Release( ) => _release.Set( );

        public void Dispose( ) => _release.Dispose( );
    }

    /// <summary>Reads of the settings file that, once held, wait until the test releases them, so a reload stays in flight.</summary>
    private sealed class HeldReads : IDisposable
    {
        private readonly ManualResetEventSlim _release = new( );

        private readonly TaskCompletionSource _started = new( TaskCreationOptions.RunContinuationsAsynchronously );

        private volatile bool _held;

        internal HeldReads( )
        {
            var durable = FileOperations.Durable;
            Files = durable with
            {
                ReadRegular = ( path, limit ) =>
                {
                    if ( _held )
                    {
                        _started.TrySetResult( );
                        Assert.True( _release.Wait( LocalNames.HoldLimit ) );
                    }

                    return durable.ReadRegular( path, limit );
                }
            };
        }

        internal FileOperations Files { get; }

        internal Task Started => _started.Task;

        internal void Hold( ) => _held = true;

        internal void Release( ) => _release.Set( );

        public void Dispose( ) => _release.Dispose( );
    }
}

file static class LocalNames
{
    internal const string FontSizeKey = "fontSize";

    internal const int FontSize = 30;

    internal const string ReadFailure = "Could not read the settings files again.";

    internal static readonly TimeSpan HoldLimit = TimeSpan.FromSeconds( 10 );
}
