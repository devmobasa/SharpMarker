using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Input;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Styles;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class LastingFailureTests
{
    [Fact]
    public void SettingWriteCardsUseWordsWhileDiagnosticsKeepTheirErrorCode( )
    {
        var notice = new SettingsWriteFailureNotice( SettingsWriteKind.ToolbarPreferences, "ui.json", SettingsError.Io, ApplicationLanguages.Shipped );
        Assert.Contains( "could not read or write the file", notice.Format( UiText.English ), StringComparison.Ordinal );
        Assert.EndsWith( "Io", notice.Diagnostic, StringComparison.Ordinal );
    }

    [Fact]
    public void InvalidConfigurationWaitsWithItsFactsAndClearsAfterAValidReload( )
    {
        using var app = new Daemon( prepare: ( _, store ) => File.WriteAllText( store.WritePath,
            """{"overlay":{"preferredOutput":"TEST"},"session":{"save":false},"drawing":{"defaultThickness":"bad"}}""" ) );
        Show( app );

        Assert.Contains( "config.json", Text( app ), StringComparison.Ordinal );
        Assert.Contains( "drawing.defaultThickness", Text( app ), StringComparison.Ordinal );
        AssertDecision( app );
        app.Controller.Handle( new Tick( app.Controller.State.Clock.After( TimeSpan.FromMinutes( 1 ) ) ) );
        AssertDecision( app );

        var store = ( ConfigurationStore ) app.Field( "_configStore" )!;
        File.WriteAllText( store.WritePath, """{"overlay":{"preferredOutput":"TEST"},"session":{"save":false}}""" );
        app.Handle( new ConfigChanged( store.Load( ) ) );

        Assert.DoesNotContain( "drawing.defaultThickness", Text( app ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( SaveError.Io, "Save as" )]
    [InlineData( SaveError.Locked, "Sessions" )]
    [InlineData( SaveError.Conflict, "Sessions" )]
    [InlineData( SaveError.InvalidExisting, "Save as" )]
    [InlineData( SaveError.MissingAsset, "Sessions" )]
    [InlineData( SaveError.AssetLimit, "Sessions" )]
    [InlineData( SaveError.InvalidDocument, "Sessions" )]
    [InlineData( SaveError.TooLarge, "Sessions" )]
    [InlineData( SaveError.FileSizeCap, "Settings" )]
    public void FailedSavesOfferTheResolutionForTheirCauseUntilASaveSucceeds( SaveError error, string action )
    {
        using var app = new Daemon( );
        Show( app );
        app.Handle( new SaveCompleted( 0, new( null, SessionOperationError.SaveFailed ) { SaveError = error } ) );

        AssertDecision( app );
        Assert.Contains( action, Text( app ), StringComparison.OrdinalIgnoreCase );
        app.SaveSessionAndWait( );

        Assert.DoesNotContain( "Session save failed", Text( app ), StringComparison.Ordinal );
    }

    /// <summary>The card says what to do about a full disk, and the log has the failure once, with the file and the exception.</summary>
    [Fact]
    public void AFullDiskIsNamedOnTheCardAndLoggedOnceWithItsFileAndException( )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-full-disk-" ).FullName;
        try
        {
            var log = Path.Combine( folder, "overlay.log" );
            using var app = new Daemon( launch: ["--daemon", "--log-file", log] );
            Show( app );
            for ( var attempt = 0; attempt < 2; attempt++ )
            {
                var failure = StorageFailure.From( "/profile/default.wayscriber", new IOException( "No space left on device", 28 ) );
                app.Handle( new SaveCompleted( 0,
                    new( null, SessionOperationError.SaveFailed ) { SaveError = SaveError.Io, Failure = failure } ) );
            }

            AssertDecision( app );
            Assert.Contains( "the disk is full; free some space", Text( app ), StringComparison.Ordinal );
            var lines = File.ReadAllText( log ).Split( "Session save failed" );
            Assert.Equal( 2, lines.Length );
            Assert.StartsWith( ": DiskFull at /profile/default.wayscriber", lines[1], StringComparison.Ordinal );
            Assert.Contains( "No space left on device", lines[1], StringComparison.Ordinal );
        }
        finally
        {
            Directory.Delete( folder, true );
        }
    }

    [Fact]
    public void InvalidConfigurationOpensTheFieldThatWasActuallyRejected( )
    {
        using var app = new Daemon( prepare: ( _, store ) => File.WriteAllText( store.WritePath,
            """{"overlay":{"preferredOutput":"TEST"},"session":{"save":false},"drawing":{"defaultThickness":"bad"}}""" ) );
        Show( app );
        var result = Click( app, "Settings" );
        var launch = Assert.Single( result.Effects.OfType<LaunchConfigurator>( ) );

        Assert.Equal( "drawing", launch.Section );
        Assert.Equal( "drawing.defaultThickness", launch.Field?.ToString( ) );
        AssertDecision( app );
    }

    [Theory]
    [InlineData( SaveError.Io, "Save As…" )]
    [InlineData( SaveError.Conflict, "Open sessions" )]
    [InlineData( SaveError.MissingAsset, "Open sessions" )]
    [InlineData( SaveError.FileSizeCap, "Settings" )]
    public void SaveFailureButtonsRunTheExistingResolution( SaveError error, string label )
    {
        using var app = new Daemon( );
        Show( app );
        app.Handle( new SaveCompleted( 0, new( null, SessionOperationError.SaveFailed ) { SaveError = error } ) );
        var result = Click( app, label );
        if ( error == SaveError.FileSizeCap )
        {
            var launch = Assert.Single( result.Effects.OfType<LaunchConfigurator>( ) );
            Assert.Equal( "session", launch.Section );
            Assert.Equal( "session.maxFileSizeMb", launch.Field?.ToString( ) );
        }
        else
        {
            var expected = error == SaveError.Io ? "session-name" : "sessions";
            Assert.Contains( app.Controller.State.Surfaces.Items, surface => surface.Id.Value == expected );
        }

        Assert.Contains( app.Controller.State.Surfaces.Items, surface => surface.Id.Value == "recoveries" );
    }

    [Theory]
    [InlineData( SessionOperationError.DestinationExists, "Save As…" )]
    [InlineData( SessionOperationError.SourceChanged, "Open sessions" )]
    [InlineData( SessionOperationError.Locked, "Open sessions" )]
    [InlineData( SessionOperationError.InvalidName, "Save As…" )]
    [InlineData( SessionOperationError.SaveFailed, "Save As…" )]
    [InlineData( SessionOperationError.LoadFailed, "Open sessions" )]
    [InlineData( SessionOperationError.Io, "Save As…" )]
    [InlineData( SessionOperationError.SavedNotFlushed, "Open sessions" )]
    [InlineData( null, "Save As…" )]
    public void OperationFailuresAlsoOfferTheirCauseSpecificAction( SessionOperationError? error, string label )
    {
        using var app = new Daemon( );
        Show( app );
        app.Handle( new SaveCompleted( 0, new( null, error ) ) );

        AssertDecision( app );
        Assert.Contains( label, Text( app ), StringComparison.Ordinal );
    }

    [Fact]
    public void AnUnreadableStyleLibraryWaitsUntilAReadableObservation( )
    {
        using var app = new Daemon( );
        Show( app );
        var paths = ( AppPaths ) app.Field( "_paths" )!;
        File.WriteAllText( paths.Styles, "{broken" );
        app.Handle( new StyleLibraryChanged( new StyleLibraryStore( paths.Styles ).Load( ) ) );

        AssertDecision( app );
        Assert.Contains( "presets", Text( app ), StringComparison.OrdinalIgnoreCase );
        File.Delete( paths.Styles );
        app.Handle( new StyleLibraryChanged( new StyleLibraryStore( paths.Styles ).Load( ) ) );

        Assert.DoesNotContain( app.Controller.State.Surfaces.Items, surface => surface.Id.Value == "recoveries" );
    }

    internal static void Show( Daemon app )
    {
        app.ShowThroughApplication( );
        app.PumpUntilShown( );
    }

    internal static string Text( Daemon app ) => string.Join( " ", app.Controller.Build( )
        .Where( node => node.Payload is WidgetVisual )
        .Select( node => (( WidgetVisual ) node.Payload).Label ) );

    private static void AssertDecision( Daemon app )
    {
        Assert.Contains( app.Controller.State.Surfaces.Items, surface => surface.Id.Value == "recoveries" );
        Assert.DoesNotContain( app.Controller.State.Surfaces.Items, surface => surface.Id.Value == "failure" );
    }

    internal static Outcome Click( Daemon app, string label )
    {
        var button = app.Controller
            .Build( )
            .Single( node => node.Payload is WidgetVisual { Kind: WidgetKinds.ActionButton } visual && visual.Label == label );
        var point = button.Bounds.Center + button.Offset;
        app.Controller.Handle( new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None ) );

        return app.Controller.Handle( new PointerButton( 0, point, MouseButton.Left, false, Modifiers.None ) );
    }
}
