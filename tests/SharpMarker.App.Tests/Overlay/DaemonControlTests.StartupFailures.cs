using SharpMarker.Config;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Styles;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    private const string InvalidJson = "{ not json";

    private const string InvalidKeybindingsJson = """
        {"overlay":{"preferredOutput":"TEST"},"session":{"save":false},"keybindings":{"tool.pen":null}}
        """;

    private const string ValidStartupJson = """
        {"overlay":{"preferredOutput":"TEST"},"session":{"save":false}}
        """;

    private const string InvalidDrawingJson = """
        {"overlay":{"preferredOutput":"TEST"},"session":{"save":false},"drawing":{"defaultThickness":"bad"}}
        """;

    private const string InvalidSessionJson = """
        {"overlay":{"preferredOutput":"TEST"},"session":{"save":false,"autosaveSeconds":"bad"}}
        """;

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AStartupFailureSurvivesAnOpeningPageChange( bool restoredDrawings )
    {
        var drawn = Scenario
            .StartCanvas( )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );
        string[] launch = restoredDrawings ? ["--active"] : ["--daemon"];
        using var daemon = new Daemon( launch: launch, saved: drawn.Session,
            prepare: ( _, store ) => File.WriteAllText( store.WritePath, InvalidDrawingJson ) );
        var previous = daemon.Controller.State.Scene.Id;
        if ( restoredDrawings )
        {
            daemon.ShowThroughApplication( );
        }

        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        if ( !restoredDrawings )
        {
            daemon.ApplyLifecycle( );
        }

        daemon.PumpUntilShown( );

        Assert.NotEqual( previous, daemon.Controller.State.Scene.Id );
        Assert.Contains( "drawing.defaultThickness", DecisionMessage( daemon ), StringComparison.Ordinal );
        Assert.Contains( "[Settings]", DecisionMessage( daemon ), StringComparison.Ordinal );
        Assert.False( daemon.Controller.NoticeToastShown );
    }

    [Fact]
    public void AnOpeningCommandsResultAndTheDecisionKeepTheirOwnSlots( )
    {
        using var daemon = new Daemon( prepare: ( _, store ) => File.WriteAllText( store.WritePath, InvalidDrawingJson ) );
        daemon.Handle( new CommandRequested( CommandNames.TogglePresenterMode ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.Equal( ChromeMode.Presenter, daemon.Controller.State.ChromeMode );
        Assert.Contains( daemon.Controller.Build( ), node => node.Key.Owner == "chrome-mode:toggle_presenter_mode" );
        Assert.Contains( "drawing.defaultThickness", DecisionMessage( daemon ), StringComparison.Ordinal );
    }

    [Fact]
    public void AnExitBeforeTheFirstFrameLeavesTheStartupConditionForTheNextShowing( )
    {
        using var daemon = new Daemon( prepare: ( _, store ) => File.WriteAllText( store.WritePath, InvalidDrawingJson ) );
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        daemon.ApplyLifecycle( );
        daemon.Handle( new CommandRequested( CommandNames.Exit ) );
        daemon.PumpUntil( ( ) => daemon.Overlay is null );
        Assert.DoesNotContain( daemon.Controller.Build( ), IsDecisionButton );

        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.Contains( "drawing.defaultThickness", DecisionMessage( daemon ), StringComparison.Ordinal );
    }

    [Fact]
    public void AStyleStartupFailureSurvivesTheOpeningBoardChange( )
    {
        using var app = new Daemon( launch: ["--active", "--mode", "whiteboard"], saved: Scenario.Start( ).Session, prepare: BreakStyleLibrary );
        app.ShowThroughApplication( );
        app.PumpUntilShown( );

        Assert.False( app.Controller.State.Backdrop.IsLive );
        Assert.Equal( "styles.json · Style library could not be restored: not valid JSON [Edit]", DecisionMessage( app ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RestoredDrawingsAndStartupFailuresJoinTheDecisionQueue( bool invalidConfiguration )
    {
        var drawn = Scenario
            .StartCanvas( )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );
        using var app = new Daemon( launch: ["--active"], saved: drawn.Session, prepare: ( paths, store ) =>
        {
            BreakStyleLibrary( paths, store );
            if ( invalidConfiguration )
            {
                File.WriteAllText( store.WritePath, InvalidKeybindingsJson );
            }
        } );
        app.ShowThroughApplication( );
        app.PumpUntilShown( );

        Assert.Contains( "[Keep] [Clear]", DecisionMessage( app ), StringComparison.Ordinal );
        Assert.Contains( invalidConfiguration ? "1 of 3" : "1 of 2", DecisionMessage( app ), StringComparison.Ordinal );
        Assert.False( app.Controller.NoticeToastShown );
    }

    [Fact]
    public void ConfigurationJoinsBeforeTheStyleStartupCondition( )
    {
        using var app = new Daemon( launch: ["--active"], prepare: ( paths, store ) =>
        {
            BreakStyleLibrary( paths, store );
            File.WriteAllText( store.WritePath, InvalidKeybindingsJson );
        } );
        app.ShowThroughApplication( );
        app.PumpUntilShown( );

        Assert.Contains( "keybindings.tool.pen", DecisionMessage( app ), StringComparison.Ordinal );
        Assert.Contains( "1 of 2", DecisionMessage( app ), StringComparison.Ordinal );
    }

    [Fact]
    public void ARejectedReloadReplacesThePendingKeybindingsCondition( )
    {
        using var daemon = new Daemon( prepare: ( _, store ) => File.WriteAllText( store.WritePath, InvalidKeybindingsJson ) );
        var store = ( ConfigurationStore ) daemon.Field( "_configStore" )!;
        File.WriteAllText( store.WritePath, InvalidJson );
        daemon.Handle( new ConfigChanged( store.Load( ) ) );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.Equal( "Configuration not applied: config.json · not valid JSON · keeping previous settings [Settings]", DecisionMessage( daemon ) );
    }

    [Theory]
    [InlineData( ValidStartupJson, null )]
    [InlineData( InvalidDrawingJson, "drawing.defaultThickness" )]
    [InlineData( InvalidKeybindingsJson, "keybindings.tool.pen" )]
    [InlineData( InvalidSessionJson, "session.autosaveSeconds" )]
    public void AReadableReloadRefreshesOrRemovesThePendingConfigurationCondition( string json, string? expected )
    {
        using var daemon = new Daemon( mode: "whiteboard", saved: Scenario.Start( ).Session,
            prepare: ( _, store ) => File.WriteAllText( store.WritePath, InvalidKeybindingsJson ) );
        var store = ( ConfigurationStore ) daemon.Field( "_configStore" )!;
        File.WriteAllText( store.WritePath, InvalidJson );
        daemon.Handle( new ConfigChanged( store.Load( ) ) );
        File.WriteAllText( store.WritePath, json );
        daemon.Handle( new ConfigChanged( store.Load( ) ) );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );
        if ( expected is null )
        {
            Assert.DoesNotContain( daemon.Controller.Build( ), IsDecisionButton );

            return;
        }

        Assert.Contains( expected, DecisionMessage( daemon ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public void AReadableStyleObservationRetiresStartupOrReloadFailure( bool startup, bool removeFile )
    {
        using var app = new Daemon( mode: "whiteboard", prepare: startup ? BreakStyleLibrary : null );
        var paths = ( AppPaths ) app.Field( "_paths" )!;
        var store = new StyleLibraryStore( paths.Styles );
        if ( !startup )
        {
            File.WriteAllText( paths.Styles, InvalidJson );
            app.Handle( new StyleLibraryChanged( store.Load( ) ) );
        }

        if ( removeFile )
        {
            File.Delete( paths.Styles );
        }
        else
        {
            Assert.True( store.Save( StyleLibrary.BuiltIns, store.Load( ).Version ).Success );
        }

        app.Handle( new StyleLibraryChanged( store.Load( ) ) );
        app.Handle( new ShowRequested( ) );
        app.ApplyLifecycle( );
        app.PumpUntilShown( );

        Assert.DoesNotContain( app.Controller.Build( ), IsDecisionButton );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public void ASessionSaveFailureWaitsForTheNextShowingUnlessASaveSucceeds( bool previouslyShown, bool saveSucceeds )
    {
        using var daemon = new Daemon( );
        if ( previouslyShown )
        {
            daemon.ShowThroughApplication( );
            daemon.PumpUntilShown( );
            daemon.Hide( );
        }

        daemon.Handle( new SaveCompleted( 0, new( null, SessionOperationError.SaveFailed ) ) );
        if ( saveSucceeds )
        {
            daemon.SaveSessionAndWait( );
        }

        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );
        if ( saveSucceeds )
        {
            Assert.DoesNotContain( daemon.Controller.Build( ), IsDecisionButton );

            return;
        }

        Assert.Contains( "the session could not be saved [Save As…]", DecisionMessage( daemon ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AStyleConflictWaitsUntilALaterReadableLibrary( bool readableAgain )
    {
        using var app = new Daemon( );
        var paths = ( AppPaths ) app.Field( "_paths" )!;
        File.WriteAllText( paths.Styles, InvalidJson );
        app.Handle( new SettingWritten( SettingsWriteKind.StyleLibrary, new( SettingsError.Conflict ) ) );
        if ( readableAgain )
        {
            File.Delete( paths.Styles );
            app.Handle( new StyleLibraryChanged( new StyleLibraryStore( paths.Styles ).Load( ) ) );
        }

        app.Handle( new CommandRequested( CommandNames.NewScene ) );
        app.ApplyLifecycle( );
        app.PumpUntilShown( );
        if ( readableAgain )
        {
            Assert.DoesNotContain( app.Controller.Build( ), IsDecisionButton );

            return;
        }

        Assert.Contains( "your last preset change was not saved", DecisionMessage( app ), StringComparison.Ordinal );
        Assert.Contains( "[Edit]", DecisionMessage( app ), StringComparison.Ordinal );
    }

    private static void BreakStyleLibrary( AppPaths paths, ConfigurationStore _ ) => File.WriteAllText( paths.Styles, InvalidJson );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AStyleReloadFailureReachesTheNextShowingsFirstFrame( bool previouslyShown )
    {
        using var daemon = new Daemon( mode: "whiteboard", saved: Scenario.Start( ).Session );
        if ( previouslyShown )
        {
            daemon.ShowThroughApplication( );
            daemon.PumpUntilShown( );
            daemon.Hide( );
        }

        var paths = ( AppPaths ) daemon.Field( "_paths" )!;
        File.WriteAllText( paths.Styles, InvalidJson );
        daemon.Handle( new StyleLibraryChanged( new StyleLibraryStore( paths.Styles ).Load( ) ) );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.Contains( "Style library not applied", DecisionMessage( daemon ), StringComparison.Ordinal );
        Assert.Contains( "[Edit]", DecisionMessage( daemon ), StringComparison.Ordinal );
    }

    [Fact]
    public void TheNewerLibraryFailureReplacesTheHeldRestoreFailure( )
    {
        using var daemon = new Daemon( prepare: BreakStyleLibrary );
        var paths = ( AppPaths ) daemon.Field( "_paths" )!;
        File.WriteAllText( paths.Styles, "[]" );
        daemon.Handle( new StyleLibraryChanged( new StyleLibraryStore( paths.Styles ).Load( ) ) );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        Assert.Contains( "Style library not applied", DecisionMessage( daemon ), StringComparison.Ordinal );
        Assert.DoesNotContain( "could not be restored", DecisionMessage( daemon ), StringComparison.Ordinal );
    }

    [Fact]
    public void AFailureBehindAToggleThatHidesWaitsForTheNextShowing( )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
        daemon.Handle( new SaveCompleted( 0, new( null, SessionOperationError.SaveFailed ) ) );
        daemon.ApplyLifecycle( );
        Assert.Null( daemon.Overlay );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.Contains( "Session save failed", DecisionMessage( daemon ), StringComparison.Ordinal );
    }

    [Fact]
    public void TheLatestSettingsWriteFailureSurvivesAnOpeningCommand( )
    {
        using var daemon = new Daemon( );
        daemon.Handle( new SettingWritten( SettingsWriteKind.StyleLibrary, new( SettingsError.Io ), Failure: SettingsButton.EditPresets ) );
        daemon.Handle( new SettingWritten( SettingsWriteKind.Configuration, new( SettingsError.Io ), Failure: SettingsButton.Shortcuts ) );
        daemon.Handle( new CommandRequested( CommandNames.NewScene ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );

        Assert.Contains( "Configuration could not be saved", DecisionMessage( daemon ), StringComparison.Ordinal );
        Assert.Contains( "[Shortcuts]", DecisionMessage( daemon ), StringComparison.Ordinal );
        Assert.DoesNotContain( "Style library", DecisionMessage( daemon ), StringComparison.Ordinal );
    }
}
