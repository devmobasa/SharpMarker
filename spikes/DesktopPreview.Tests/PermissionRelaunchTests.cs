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
}
