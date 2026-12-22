using System.Text.Json;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class PreviewProfileTests
{
    [AvaloniaFact]
    public async Task AContendedReleaseMarkerDoesNotDelayFirstRunOnboarding( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var marker = directory.File( "whats-new.json" );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), seedOnboarding: false );

        var held = FileOperations.Durable.TryLock( marker + PathNames.Lock );
        Assert.NotNull( held );

        var startup = Task.CompletedTask;
        try
        {
            startup = panel.InitializeRecoveryAsync( );
            await startup.WaitAsync( FileOperations.Durable.LockRetryBudget / 2 );

            Assert.Equal( TourProgress.Pending, session.Preferences.Onboarding?.Tour );
            Assert.False( File.Exists( marker ) );
        }
        finally
        {
            held.Dispose( );
            await startup;
            await panel.SettingsSaved;
            await panel.CloseRecoveryAsync( );
        }

        Assert.True( File.Exists( marker ) );
    }

    [AvaloniaFact]
    public async Task ToolbarSettingsAndStylesSurviveARestartAndTheHostsFixedValuesAreNeverWritten( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: settings );
        panel.Show( );
        EditingTestHost.Pump( );
        await panel.InitializeRecoveryAsync( );

        // toolbar layout
        session.Execute( CommandNames.ToolbarLayoutAdvanced );

        // a setting the overlay writes
        var effective = session.Controller.State.Config;
        var moved = effective.Passthrough with { ChipPosition = PassthroughChipPosition.BottomLeft };
        session.Apply( Outcome.With( new SaveConfiguration( effective with { Passthrough = moved } ) ) );

        // a renamed palette
        var styles = session.Controller.State.StyleLibrary;
        var palettes = styles.Palettes.SetItem( 0, styles.Palettes[0] with { Name = RenamedPalette } );
        session.Apply( Outcome.With( new SaveStyleLibrary( styles.Presets, palettes, styles.PresetSlots ) ) );

        await panel.SettingsSaved;
        await panel.CloseRecoveryAsync( );
        panel.Dispose( );
        await panel.SettingsSaved;
        panel.Close( );

        var written = JsonSerializer.Deserialize( File.ReadAllBytes( directory.File( "config.json" ) ), ConfigJson.Default.AppConfig )!;
        Assert.Equal( new AppConfig( ).Session.Save, written.Session.Save );
        Assert.Equal( new AppConfig( ).Passthrough.Chip, written.Passthrough.Chip );
        Assert.Equal( new AppConfig( ).Overlay.OnboardingHints, written.Overlay.OnboardingHints );
        Assert.Equal( PassthroughChipPosition.BottomLeft, written.Passthrough.ChipPosition );

        var restored = new PreviewSession( );
        using var reopened = PanelTestFactory.Create( windowed: true, ( ) => { }, restored, settingsPath: settings );
        try
        {
            reopened.Show( );
            EditingTestHost.Pump( );
            await reopened.InitializeRecoveryAsync( );
            Assert.Equal( ToolbarLayout.Advanced, restored.Controller.State.Toolbar.Layout );
            Assert.Equal( PassthroughChipPosition.BottomLeft, restored.Controller.State.Config.Passthrough.ChipPosition );
            Assert.Equal( PassthroughChip.Hidden, restored.Controller.State.Config.Passthrough.Chip );
            Assert.Equal( written.Session, restored.Controller.State.Config.Session );
            Assert.Equal( RenamedPalette, restored.Controller.State.StyleLibrary.Palettes[0].Name );
            Assert.NotNull( EditingTestHost.FindToolbar( restored ).Layout.Find( "tool.rectangle" ) );
        }
        finally
        {
            await reopened.CloseRecoveryAsync( );
            reopened.Dispose( );
            await reopened.SettingsSaved;
            reopened.Close( );
        }
    }

    [Fact]
    public void ADamagedFileIsLeftInPlaceReportedAndItsDefaultsApply( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        File.WriteAllText( directory.File( "ui.json" ), "{broken" );
        var profile = new PreviewProfile( directory.Root );

        var loaded = profile.Load( );

        Assert.Contains( loaded.Problems, problem => problem( UiText.English ).StartsWith( "ui.json", StringComparison.Ordinal ) );
        Assert.Equal( "{broken", File.ReadAllText( directory.File( "ui.json" ) ) );
        Assert.Equal( PreviewProfile.DefaultConfig.Toolbar.PositionX, loaded.Toolbar.PositionX );
        Assert.Equal( PreviewProfile.DefaultConfig.Toolbar.Layout, loaded.Toolbar.Layout );
    }

    [Fact]
    public void CommandChordsReachTheSharedCtrlBindingsButTheSystemsChordsStayWithMacOs( )
    {
        using var session = new PreviewSession( );
        session.AddTestScene( );
        var keys = new PreviewKeys( );
        var shapes = session.Snapshot.Document.Active.Shapes.Length;

        var undo = new KeyEventArgs { Key = Key.Z, KeySymbol = "z", KeyModifiers = KeyModifiers.Meta };
        Assert.Equal( PreviewKeyRoute.Delivered, keys.RouteControls( session, undo, pressed: true, canStart: true ) );
        Assert.Equal( PreviewKeyRoute.Delivered, keys.RouteControls( session, undo, pressed: false, canStart: true ) );
        Assert.Equal( shapes - 1, session.Snapshot.Document.Active.Shapes.Length );

        var redo = new KeyEventArgs { Key = Key.Y, KeySymbol = "y", KeyModifiers = KeyModifiers.Meta };
        Assert.Equal( PreviewKeyRoute.Delivered, keys.RouteControls( session, redo, pressed: true, canStart: true ) );
        Assert.Equal( PreviewKeyRoute.Delivered, keys.RouteControls( session, redo, pressed: false, canStart: true ) );
        Assert.Equal( shapes, session.Snapshot.Document.Active.Shapes.Length );

        foreach ( var key in new[] { Key.Q, Key.H, Key.Tab } )
        {
            var args = new KeyEventArgs { Key = key, KeyModifiers = KeyModifiers.Meta };
            Assert.Equal( PreviewKeyRoute.Ignored, keys.RouteControls( session, args, pressed: true, canStart: true ) );
        }
    }

    private const string RenamedPalette = "Renamed on Mac";
}
