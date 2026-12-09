using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class PermissionRelaunchTests
{
    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task ACancelledPermissionRelaunchKeepsDrawVisibleWithItsInk( bool cancelPrompt )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var quits = 0;
        var dialogs = new SessionFeatureTests.SessionDialogs { Decision = cancelPrompt ? UnsavedDecision.Cancel : UnsavedDecision.Save };
        using var panel = PanelTestFactory.Create( true, ( ) => quits++, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        PreviewTestSteps.ShowPanel( panel );
        await panel.InitializeRecoveryAsync( );
        panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        session.AddTestScene( );
        var document = session.Snapshot.Document;
        Assert.True( panel.IsDrawing );
        Assert.True( session.HasChanges );

        await panel.RequestQuitAsync( );
        EditingTestHost.Pump( );

        Assert.Equal( 0, quits );
        Assert.True( panel.IsInkVisible );
        Assert.True( panel.IsDrawing );
        Assert.Same( document, session.Snapshot.Document );
        Assert.Single( document.Active.Shapes );
        Assert.True( session.HasChanges );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    [InlineData( null )]
    public async Task PermissionRelaunchRestoresThePreviousOverlayModeAfterRecovery( bool? drawing )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var saved = new PreviewSession( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        var path = (( IPreviewRecoveryHost ) panel).SessionFiles.DefaultPath;
        saved.AddTestScene( );
        SavedDrawings.Save( path, saved.Snapshot );
        PreviewTestSteps.ShowPanel( panel );

        var mode = Mode( drawing );
        var start = PreviewPermissionHelper.RelaunchStart( "/Applications/Wayscriber.app", mode );
        var resume = PreviewPermissionHelper.ResumeOverlay( start.ArgumentList.Skip( 3 ) );

        await PreviewApplication.InitializePanelAsync( panel, resume );
        EditingTestHost.Pump( );

        var expected = saved.Snapshot.Document.Active.Shapes.Select( shape => shape.Id );
        var recovered = session.Snapshot.Document.Active.Shapes.Select( shape => shape.Id );

        Assert.Equal( expected, recovered );
        Assert.Equal( mode, resume );
        Assert.Equal( drawing is not null, panel.IsInkVisible );
        Assert.Equal( drawing == true, panel.IsDrawing );
        await panel.CloseRecoveryAsync( );
    }

    private static PermissionRelaunchOverlay Mode( bool? drawing ) => drawing switch
    {
        true => PermissionRelaunchOverlay.Drawing,
        false => PermissionRelaunchOverlay.PassThrough,
        null => PermissionRelaunchOverlay.Hidden
    };
}
