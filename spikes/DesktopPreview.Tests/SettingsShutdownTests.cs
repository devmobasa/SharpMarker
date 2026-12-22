using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SettingsShutdownTests
{
    [AvaloniaFact]
    public async Task AShutdownDeadlineDoesNotWaitForeverOrDiscardPendingWrites( )
    {
        using var release = new ManualResetEventSlim( );
        var queue = new PreviewSettingsQueue( ( _, _ ) => { } );
        var writes = 0;
        queue.Save( HostSetting.Toolbar, ( ) =>
        {
            release.Wait( );
            writes++;
        } );

        queue.Save( HostSetting.Overlay, ( ) => writes++ );

        try
        {
            Assert.False( queue.DrainForShutdown( TimeSpan.Zero ) );
            Assert.Equal( 0, writes );
        }
        finally
        {
            release.Set( );
            await queue.Saved;
        }

        Assert.True( queue.DrainForShutdown( TimeSpan.Zero ) );
        Assert.Equal( 2, writes );
    }

    [AvaloniaFact]
    public async Task QueuedSettingsCompleteWhileTheOwnerDispatcherIsBlocked( )
    {
        using var started = new ManualResetEventSlim( );
        using var release = new ManualResetEventSlim( );
        var failures = new List<string>( );
        var written = new List<string>( );
        var queue = new PreviewSettingsQueue( ( notice, _ ) => failures.Add( notice( UiText.English ) ) );
        queue.Save( HostSetting.Toolbar, ( ) =>
        {
            started.Set( );
            release.Wait( );
            written.Add( "first" );
        } );

        queue.Save( HostSetting.Overlay, ( ) => written.Add( "second" ) );

        try
        {
            Assert.True( started.Wait( TimeSpan.FromSeconds( WorkerTimeoutSeconds ) ) );
            release.Set( );

            Assert.True( queue.Saved.Wait( TimeSpan.FromSeconds( WorkerTimeoutSeconds ) ) );
            Assert.Equal( ["first", "second"], written );
            Assert.Empty( failures );
        }
        finally
        {
            release.Set( );
            await queue.Saved;
        }
    }

    [AvaloniaFact]
    public async Task SystemShutdownDrainsToolbarConfigurationAndPaletteWithoutPumpingTheOwner( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            session.Execute( CommandNames.ToolbarLayoutAdvanced );

            var config = session.Controller.State.Config;
            var moved = config.Passthrough with { ChipPosition = PassthroughChipPosition.BottomLeft };
            session.Apply( Outcome.With( new SaveConfiguration( config with { Passthrough = moved } ) ) );

            var state = session.Controller.State;
            var palettes = state.StyleLibrary.Palettes.SetItem( 0, state.StyleLibrary.Palettes[0] with { Name = ShutdownPalette } );
            session.Apply( Outcome.With( new SaveStyleLibrary( state.StyleLibrary.Presets, palettes, state.StyleLibrary.PresetSlots ) ) );

            panel.CloseForSystemShutdown( );

            Assert.True( panel.SettingsSaved.IsCompletedSuccessfully );
            var restored = new PreviewProfile( directory.Root ).Load( );
            Assert.Equal( ToolbarLayout.Advanced, restored.Toolbar.Layout );
            Assert.Equal( PassthroughChipPosition.BottomLeft, restored.Authored.Passthrough.ChipPosition );
            Assert.Equal( ShutdownPalette, restored.Styles.Palettes[0].Name );
        }
        finally
        {
            await panel.SettingsSaved;
            panel.Dispose( );
            panel.Close( );
        }
    }

    private const int WorkerTimeoutSeconds = 2;

    private const string ShutdownPalette = "Queued before logout";
}
