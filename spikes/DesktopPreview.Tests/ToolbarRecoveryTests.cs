using Avalonia.Headless.XUnit;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ToolbarRecoveryTests
{
    [AvaloniaFact]
    public async Task DraggedPositionSurvivesRestartWithoutMakingTheDrawingDirty( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: settings, windowedSample: false );
        panel.Show( );
        EditingTestHost.Pump( );
        await panel.InitializeRecoveryAsync( );
        session.MarkSaved( session.Snapshot );
        panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        var toolbar = EditingTestHost.FindToolbar( session );
        var grip = toolbar.Layout.Find( "grip" )!.Bounds.Center + toolbar.Shift;
        session.Handle( new PointerButton( session.Now, grip, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, grip + new Vector2( 60, 100 ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, grip + new Vector2( 60, 100 ), MouseButton.Left, false, Modifiers.None ) );
        var position = Position( session );
        await panel.SettingsSaved;
        Assert.False( session.HasChanges );
        Assert.True( File.Exists( directory.File( "ui.json" ) ) );
        Assert.True( await panel.FlushRecoveryAsync( ) );
        var checkpoint = directory.File( "recovery.json" );
        if ( OperatingSystem.IsWindows( ) )
        {
            Assert.False( File.Exists( checkpoint ) );
        }
        else
        {
            Assert.DoesNotContain( "\"toolbar\"", File.ReadAllText( checkpoint ) );
        }

        await panel.CloseRecoveryAsync( );
        panel.Dispose( );
        panel.Close( );
        var restored = new PreviewSession( );
        using var reopened = PanelTestFactory.Create( windowed: true, ( ) => { }, restored, settingsPath: settings, windowedSample: false );
        try
        {
            reopened.Show( );
            EditingTestHost.Pump( );
            await reopened.InitializeRecoveryAsync( );
            Assert.Equal( position, Position( restored ) );
            Assert.False( restored.HasChanges );
            Assert.False( reopened.IsDrawing );
            reopened.ToggleDrawing( );
            EditingTestHost.Pump( );
            Assert.NotEmpty( EditingTestHost.FindToolbar( restored ).Layout.Boxes );
        }
        finally
        {
            await reopened.CloseRecoveryAsync( );
            reopened.Dispose( );
            reopened.Close( );
        }
    }

    private static (float X, float Y) Position( PreviewSession session ) =>
        (session.Controller.State.Toolbar.PositionX, session.Controller.State.Toolbar.PositionY);
}
