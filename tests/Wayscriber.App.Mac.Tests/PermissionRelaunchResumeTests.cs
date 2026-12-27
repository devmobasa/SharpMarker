using Avalonia.Headless.XUnit;

namespace Wayscriber.App.Mac.Tests;

/// <summary>The Mac app reopens the overlay it had before a permission relaunch.</summary>
public sealed class PermissionRelaunchResumeTests
{
    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    [InlineData( null )]
    public async Task PermissionRelaunchRestoresThePreviousOverlayModeAfterRecovery( bool? drawing )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "A permission relaunch is macOS only, and the Windows session path waits for the profile." );

        using var directory = new PreviewTemporaryDirectory( );
        using var saved = new PreviewSession( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );
        var path = (( IPreviewRecoveryHost ) panel).SessionFiles.DefaultPath;
        saved.AddTestScene( );
        SavedDrawings.Save( path, saved.Snapshot );

        var mode = Mode( drawing );
        var start = PreviewPermissionHelper.RelaunchStart( "/Applications/Wayscriber.app", mode );
        var relaunchArgs = start.ArgumentList.Skip( 3 ).ToArray( );
        var resume = PreviewPermissionHelper.ResumeOverlay( relaunchArgs );
        var background = relaunchArgs.Contains( Program.BackgroundOption );
        var openDrawing = PreviewApplication.ShouldOpenDrawingOnStartup( windowed: false, launchCheck: false, background, resume );

        await PreviewApplication.InitializeMacOwnerAsync( panel, resume, openDrawing, initializeShortcuts: false );
        EditingTestHost.Pump( );

        var expected = saved.Snapshot.Document.Active.Shapes.Select( shape => shape.Id );
        var recovered = session.Snapshot.Document.Active.Shapes.Select( shape => shape.Id );

        Assert.Equal( expected, recovered );
        Assert.Equal( mode, resume );
        Assert.False( panel.IsVisible );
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
