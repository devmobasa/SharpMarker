using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Wayscriber.Config;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.Configurator.Tests;

public sealed partial class SavedSessionsCardTests
{
    [AvaloniaTheory]
    [InlineData( false, "Clear tool state", false )]
    [InlineData( true, "Clear tool state", false )]
    [InlineData( true, "清空工具状态", false )]
    [InlineData( false, "Clear tool state", true )]
    public async Task ClearToolStateRequiresConfirmationAndRefusesTheSessionInUse( bool chinese, string query, bool lengthened )
    {
        var text = chinese ? ConfiguratorTestText.ForScenario( null ) : ConfiguratorText.English;
        if ( lengthened )
        {
            text = ConfiguratorTestText.Lengthened( );
        }

        var config = new AppConfig { Drawing = new( ) { SmoothingPasses = 3 } };
        await Run( async ( host, path ) =>
        {
            host.Window.Width = host.Window.MinWidth;
            host.Window.Height = host.Window.MinHeight;

            var before = File.ReadAllBytes( path );
            OpenToolStateResult( host.Window, query );
            await Until( ( ) => host.Exists( SavedSessionsNames.Of( 0, SavedSessionsNames.ClearTools ) ) );
            host.Window.UpdateLayout( );

            var clear = host.Find<Button>( path, SavedSessionsNames.ClearTools );
            await Until( ( ) => ReferenceEquals( clear, host.Window.FocusManager!.GetFocusedElement( ) ) );
            Assert.Contains( clear.GetVisualAncestors( ).OfType<Control>( ), RowSpotlight.IsShown );
            Assert.Equal( before, File.ReadAllBytes( path ) );
            Assert.False( host.Exists( SavedSessionsNames.Of( host.Index( path ), SavedSessionsNames.ConfirmClear ) ) );

            host.Click( path, SavedSessionsNames.ClearTools );
            host.Window.UpdateLayout( );
            AssertToolStatePromptFits( host.Window, text.SavedSessions );
            Assert.True( host.Exists( SavedSessionsNames.Of( host.Index( path ), SavedSessionsNames.ConfirmClear ) ) );
            Assert.Equal( before, File.ReadAllBytes( path ) );
            host.Click( path, SavedSessionsNames.CancelClear );
            Assert.Equal( before, File.ReadAllBytes( path ) );

            using ( SessionStore.TryAcquireOwnership( path ) )
            {
                host.Click( path, SavedSessionsNames.ClearTools );
                host.Click( path, SavedSessionsNames.ConfirmClear );
                await Until( ( ) => host.Status == text.SavedSessions.Errors[SessionLibraryError.InUse], ( ) => host.Status );
                Assert.Equal( before, File.ReadAllBytes( path ) );
            }

            using var store = new SessionStore( path );
            using var original = store.Load( ).Value!;
            host.Click( path, SavedSessionsNames.ClearTools );
            host.Click( path, SavedSessionsNames.ConfirmClear );
            await Until( ( ) => host.Status == text.SavedSessions.ClearedTools( "Lecture 4" ), ( ) => host.Status );

            using var reopened = new SessionStore( path );
            using var loaded = reopened.Load( ).Value!;
            Assert.Equal( 3, loaded.Session.Tools.SmoothingPasses );
            Assert.Equal( original.Session.Document.Boards.Length, loaded.Session.Document.Boards.Length );
            Assert.Equal( original.Session.Document.Scenes.Length, loaded.Session.Document.Scenes.Length );
        }, config, files: FastLocks.Operations, text: text );
    }

    /// <summary>An action on one session builds the rows again, and what was typed for another session stays.</summary>
    [AvaloniaFact]
    public async Task AnActionKeepsWhatWasTypedForOtherSessions( )
    {
        await Run( async ( host, path ) =>
        {
            var other = Saved( host.Paths, "Seminar", "Seminar 1" );
            await Refreshed( host );
            SettingsWindowTests.Type( host.Find<TextBox>( path, SavedSessionsNames.DisplayName ), "Week 4" );
            SettingsWindowTests.Type( host.Find<TextBox>( path, SavedSessionsNames.MoveTarget ), "elsewhere" );
            SettingsWindowTests.Type( host.Find<TextBox>( other, SavedSessionsNames.DisplayName ), "Seminar 2" );
            SettingsWindowTests.Type( host.Find<TextBox>( other, SavedSessionsNames.MoveTarget ), "archive" );

            host.Click( other, SavedSessionsNames.SaveName );
            await Until( ( ) => host.Status == "Renamed session to Seminar 2." );

            Assert.Equal( "Week 4", host.Find<TextBox>( path, SavedSessionsNames.DisplayName ).Text );
            Assert.Equal( "elsewhere", host.Find<TextBox>( path, SavedSessionsNames.MoveTarget ).Text );
            Assert.Equal( "Seminar 2", host.Find<TextBox>( other, SavedSessionsNames.DisplayName ).Text );
            Assert.Equal( SessionLibrary.SiblingTarget( other, "moved" ), host.Find<TextBox>( other, SavedSessionsNames.MoveTarget ).Text );

            await Refreshed( host );
            Assert.Equal( "elsewhere", host.Find<TextBox>( path, SavedSessionsNames.MoveTarget ).Text );
        } );
    }

    [AvaloniaFact]
    public async Task EverySessionsControlsAreToldApart( )
    {
        await Run( async ( host, path ) =>
        {
            var other = Saved( host.Paths, "Seminar", "Seminar 1" );
            await Refreshed( host );

            ControlNameTests.AssertOwnNames( host.Window );
            Assert.EndsWith( ", Seminar 1", AutomationProperties.GetName( host.Find<Button>( other, SavedSessionsNames.Forget ) ), StringComparison.Ordinal );
        } );
    }

    [AvaloniaFact]
    public async Task ARefusedActionKeepsItsOwnTypedText( )
    {
        await Run( async ( host, path ) =>
        {
            SettingsWindowTests.Type( host.Find<TextBox>( path, SavedSessionsNames.MoveTarget ), "elsewhere" );
            using ( SessionStore.TryAcquireOwnership( path ) )
            {
                host.Click( path, SavedSessionsNames.Move );
                await Until( ( ) => host.Status == ConfiguratorText.English.SavedSessions.Errors[SessionLibraryError.InUse], ( ) => host.Status );
            }

            Assert.Equal( "elsewhere", host.Find<TextBox>( path, SavedSessionsNames.MoveTarget ).Text );
        }, files: FastLocks.Operations );
    }

    /// <summary>The focus stays on the pressed button; a question takes it to Cancel and gives it back; Refresh has it after a Forget.</summary>
    [AvaloniaFact]
    public async Task TheKeyboardFocusStaysInTheCardAcrossItsActions( )
    {
        await Run( async ( host, path ) =>
        {
            FocusAndPress( host, path, SavedSessionsNames.Reveal );
            await Until( ( ) => host.Status == "Opened folder for Lecture 4." );
            Assert.Same( host.Find<Button>( path, SavedSessionsNames.Reveal ), host.Window.FocusManager!.GetFocusedElement( ) );

            FocusAndPress( host, path, SavedSessionsNames.ClearTools );
            Assert.Same( host.Find<Button>( path, SavedSessionsNames.CancelClear ), host.Window.FocusManager.GetFocusedElement( ) );
            FocusAndPress( host, path, SavedSessionsNames.CancelClear );
            Assert.Same( host.Find<Button>( path, SavedSessionsNames.ClearTools ), host.Window.FocusManager.GetFocusedElement( ) );

            FocusAndPress( host, path, SavedSessionsNames.Move );
            var moved = SessionLibrary.SiblingTarget( path, "moved" );
            await Until( ( ) => host.Status == "Moved Lecture 4 to " + moved + ".", ( ) => host.Status );
            Assert.Same( host.Find<Button>( moved, SavedSessionsNames.Move ), host.Window.FocusManager.GetFocusedElement( ) );

            FocusAndPress( host, moved, SavedSessionsNames.Forget );
            await Until( ( ) => host.Exists( SavedSessionsNames.Empty ) );
            Assert.Same( AboutWindowTests.Find<Button>( host.Window, SavedSessionsNames.Refresh ), host.Window.FocusManager.GetFocusedElement( ) );
        } );
    }

    [AvaloniaFact]
    public async Task ADestinationIsChosenWithBrowse( )
    {
        await Run( async ( host, path ) =>
        {
            var target = System.IO.Path.Combine( host.Paths.SessionsDirectory, "chosen.wayscriber" );
            var picker = new RecordingPicker( target );
            host.Window.FolderPicker = picker;

            host.Click( path, SavedSessionsNames.MoveTarget + PathField.BrowseSuffix );
            await Until( ( ) => host.Find<TextBox>( path, SavedSessionsNames.MoveTarget ).Text == target );
            Assert.Equal( (SessionLibrary.SiblingTarget( path, "moved" ), "Lecture moved.wayscriber"), picker.Asked );

            host.Click( path, SavedSessionsNames.Move );
            await Until( ( ) => host.Status == "Moved Lecture 4 to " + target + ".", ( ) => host.Status );
            Assert.True( File.Exists( target ) );
        } );
    }

    private sealed class RecordingPicker( string chosen ) : IFolderPicker
    {
        internal (string? Start, string Suggested) Asked { get; private set; }

        public Task<string?> PickAsync( Control owner, string title, string? start ) => Task.FromResult<string?>( null );

        public Task<string?> PickFileAsync( Control owner, string title, string? start, string suggestedName )
        {
            Asked = (start, suggestedName);

            return Task.FromResult<string?>( chosen );
        }
    }

    private static async Task Refreshed( Host host )
    {
        Host.Press( AboutWindowTests.Find<Button>( host.Window, SavedSessionsNames.Refresh ) );
        await Until( ( ) => host.Status.Length == 0 );
    }

    private static void FocusAndPress( Host host, string path, string part )
    {
        var button = host.Find<Button>( path, part );
        Assert.True( button.Focus( ) );
        Host.Press( button );
    }

    [AvaloniaFact]
    public async Task AToolStateSearchWaitsForAnEmptyCardAndRevealsRefreshWithoutChangingSessionFiles( )
    {
        await Run( async ( host, path ) =>
        {
            var before = File.ReadAllBytes( path );
            Assert.True( host.Library.Forget( path ).Success );
            Host.Press( AboutWindowTests.Find<Button>( host.Window, SavedSessionsNames.Refresh ) );
            EditorTests.SelectSection( host.Window, UiLanguageNames.Section );

            OpenToolStateResult( host.Window, "Clear tool state" );
            await Until( ( ) => host.Exists( SavedSessionsNames.Empty ) );

            var refresh = AboutWindowTests.Find<Button>( host.Window, SavedSessionsNames.Refresh );
            await Until( ( ) => ReferenceEquals( refresh, host.Window.FocusManager!.GetFocusedElement( ) ) );
            Assert.Contains( refresh.GetVisualAncestors( ).OfType<Control>( ), RowSpotlight.IsShown );
            Assert.Equal( before, File.ReadAllBytes( path ) );
        } );
    }

    private static void OpenToolStateResult( EditorWindow window, string query )
    {
        var search = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );
        search.Focus( );
        SettingsWindowTests.Type( search, query );
        window.UpdateLayout( );

        // Command aliases can also match the query; select the saved-session action from the results.
        var name = SearchResultsView.ResultName( SearchKind.LibraryAction, SettingNames.Session, SavedSessionsNames.ClearTools );
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, name ) );
    }

    private static void AssertToolStatePromptFits( EditorWindow window, SavedSessionsText text )
    {
        var prompt = window
            .GetVisualDescendants( )
            .OfType<TextBlock>( )
            .Single( block => block.Text == text.ConfirmToolsPrompt( "Lecture 4" ) );

        Assert.True( prompt.TextLayout.WidthIncludingTrailingWhitespace <= prompt.Bounds.Width + LayoutTolerance );
    }

    private const double LayoutTolerance = 1;
}
