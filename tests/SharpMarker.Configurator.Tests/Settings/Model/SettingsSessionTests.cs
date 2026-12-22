using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The settings session holds both documents, the save session over them and the guard of the controls made from them, without a window:
/// a control made before a later build or load reports to nothing, a close waits for its question or for the save that runs, and an edit
/// leaves every other section as it was.
/// </summary>
public sealed class SettingsSessionTests
{
    [Fact]
    public async Task AControlMadeBeforeALaterBuildOrLoadReportsToNothing( )
    {
        await WithSession( async session =>
        {
            var first = session.CurrentBuild( );
            Assert.True( first( ) );

            session.StartBuild( );
            var second = session.CurrentBuild( );
            Assert.False( first( ) );
            Assert.True( second( ) );

            session.Edit( SettingsCatalogNames.Drawing, "defaultThickness", JsonValue.Create( 12 ) );
            Assert.True( await session.ReadAgainAsync( SaveScope.Config, discard: true ) );
            Assert.False( second( ) );
            Assert.Equal( 1, session.Builds );
        } );
    }

    [Fact]
    public async Task ACloseWaitsForItsQuestionOrTheSaveThatRuns( )
    {
        await WithSession( session =>
        {
            Assert.False( session.HoldClose( dirty: false ) );
            Assert.True( session.HoldClose( dirty: true ) );
            Assert.IsType<SaveSession.AskingToClose>( session.Save );

            var saving = session.StartSaving( new SaveRequest( ), focus: null );
            Assert.True( saving.FromClosePrompt );
            Assert.False( session.AcceptsSave );
            Assert.False( session.CloseWithoutSaving( ) );

            session.ContinueEditing( );
            Assert.False( session.Save.IsAskingToClose );
            Assert.True( session.HoldClose( dirty: true ) );
            session.FinishSaving( complete: false, dirty: true );
            Assert.IsType<SaveSession.AskingToClose>( session.Save );

            Assert.True( session.CloseWithoutSaving( ) );
            Assert.False( session.HoldClose( dirty: true ) );
            Assert.False( session.AcceptsSave );

            return Task.CompletedTask;
        } );
    }

    /// <summary>
    /// A save may write with nothing unsaved, as a broken file's replacement does. A close asked for meanwhile waits for it rather than
    /// ending the process mid-write, and the window closes once it completes, or stays open when it fails.
    /// </summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task ACloseDuringASaveWithNothingUnsavedWaitsAndClosesOnceItCompletes( bool complete )
    {
        await WithSession( session =>
        {
            session.StartSaving( new SaveRequest( SaveScope.Config, ReplaceBrokenFile: true ), focus: null );

            Assert.True( session.HoldClose( dirty: false ) );
            Assert.False( session.Save.IsAskingToClose );
            Assert.False( session.CloseWithoutSaving( ) );

            session.FinishSaving( complete, dirty: false );
            if ( complete )
            {
                Assert.IsType<SaveSession.Closing>( session.Save );
            }
            else
            {
                Assert.IsType<SaveSession.Editing>( session.Save );
            }

            return Task.CompletedTask;
        } );
    }

    /// <summary>
    /// A close asked for while a save with unsaved edits is written is honoured: the window closes once the save completes and nothing is
    /// unsaved, and the close question shows again when something still is.
    /// </summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task ACloseDuringASaveWithUnsavedEditsClosesOnceItCompletesOrAsksAgain( bool complete )
    {
        await WithSession( session =>
        {
            session.StartSaving( new SaveRequest( ), focus: null );

            Assert.True( session.HoldClose( dirty: true ) );
            Assert.True( session.Save.IsAskingToClose );
            Assert.False( session.CloseWithoutSaving( ) );

            session.FinishSaving( complete, dirty: !complete );
            if ( complete )
            {
                Assert.IsType<SaveSession.Closing>( session.Save );
            }
            else
            {
                Assert.IsType<SaveSession.AskingToClose>( session.Save );
            }

            return Task.CompletedTask;
        } );
    }

    /// <summary>
    /// A reload or a discard reads as a state of its own: nothing saves, reads again or closes without saving until it finishes, and the
    /// close question that showed shows again afterwards until a refresh finds nothing unsaved.
    /// </summary>
    [Fact]
    public async Task AReadKeepsSavesAndOtherReadsOutAndReturnsToTheCloseQuestion( )
    {
        await WithSession( async session =>
        {
            Assert.True( session.HoldClose( dirty: true ) );

            Assert.True( session.StartReading( ) );
            Assert.True( session.Save.IsAskingToClose );
            Assert.False( session.AcceptsSave );
            Assert.False( session.StartReading( ) );
            Assert.False( session.CloseWithoutSaving( ) );

            await session.ReadAgainAsync( SaveScope.Config, discard: false );

            Assert.IsType<SaveSession.AskingToClose>( session.Save );
            Assert.False( session.SettleCloseQuestion( dirty: false ) );
            Assert.True( session.AcceptsSave );
        } );
    }

    [Fact]
    public async Task AnEditLeavesEveryOtherSectionTheSameInstance( )
    {
        await WithSession( session =>
        {
            var before = session.Document.Config;

            session.Edit( SettingsCatalogNames.Drawing, "defaultThickness", JsonValue.Create( 12 ) );

            var after = session.Document.Config;
            Assert.Equal( 12, after.Drawing.DefaultThickness );
            Assert.Same( before.Capture, after.Capture );
            Assert.Same( before.Toolbar, after.Toolbar );
            Assert.True( session.IsDirty );
            Assert.Same( session.Snapshot, session.Snapshot );
            Assert.Same( after, session.Snapshot.Config );

            return Task.CompletedTask;
        } );
    }

    /// <summary>Whatever a number passes on its way to the one meant, it leaves no trace in the settings it limits.</summary>
    [Fact]
    public async Task NoNumberLeavesATraceOfTheValuesOnTheWayToTheOneMeant( )
    {
        await WithSession( session =>
        {
            session.Document.Update( config => config with { Drawing = config.Drawing with { EraserSize = 20 } } );
            var before = session.Snapshot;
            foreach ( var (section, key, value) in Numbers( before ) )
            {
                var (min, max, _) = SettingRanges.Of( section, key );
                session.Edit( section, key, JsonValue.Create( min ) );
                session.Edit( section, key, JsonValue.Create( max ) );
                session.Edit( section, key, value.DeepClone( ) );

                Assert.True( JsonNode.DeepEquals( before.Section( section ), session.Snapshot.Section( section ) ), section + "." + key );
                session.EndEdit( );
            }

            return Task.CompletedTask;
        } );
    }

    [Fact]
    public async Task AnotherChangeOfTheSectionStaysWhenTheSameNumberChangesAgain( )
    {
        await WithSession( session =>
        {
            session.Edit( SettingsCatalogNames.Drawing, "maxThickness", JsonValue.Create( 4 ) );
            session.Document.Update( config => config with { Drawing = config.Drawing with { FontSize = 31 } } );
            session.Edit( SettingsCatalogNames.Drawing, "maxThickness", JsonValue.Create( 40 ) );

            Assert.Equal( 31, session.Document.Config.Drawing.FontSize );
            Assert.Equal( 40, session.Document.Config.Drawing.MaxThickness );
            Assert.Equal( 4, session.Document.Config.Drawing.DefaultThickness );

            return Task.CompletedTask;
        } );
    }

    private static (string Section, string Key, JsonNode Value)[] Numbers( ConfigSnapshot snapshot ) =>
    [
        .. SettingsJson.Sections
            .Where( section => section != "schemaVersion" )
            .SelectMany( section => snapshot
                .Section( section )
                .Where( setting => setting.Value is JsonValue value && value.GetValueKind( ) == JsonValueKind.Number )
                .Select( setting => (section, setting.Key, setting.Value!) ) )
    ];

    private static async Task WithSession( Func<SettingsSession, Task> test )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-session-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var styles = new StyleLibraryDocument( new StyleLibraryStore( paths.Styles ) );
            await styles.LoadAsync( );

            await test( new SettingsSession( document, styles ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
