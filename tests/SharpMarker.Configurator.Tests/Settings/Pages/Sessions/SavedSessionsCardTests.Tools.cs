using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator.Tests;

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
        }, config, text: text );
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
