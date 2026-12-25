using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop.Tests;

public sealed class VectorExportLifetimeTests
{
    [AvaloniaTheory]
    [InlineData( CommandNames.SaveScenePdf, false )]
    [InlineData( CommandNames.ExportSvgBoard, false )]
    [InlineData( CommandNames.SaveScenePdf, true )]
    [InlineData( CommandNames.ExportSvgBoard, true )]
    public async Task HiddenExportFinishesWithoutRevealButReplacementRejectsTheDialog( string command, bool replace )
    {
        using var directory = new PreviewTemporaryDirectory( );

        using var session = new PreviewSession( );

        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );

        var dialogs = new VectorExportTests.ExportDialogs { Pending = pending };

        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        PreviewTestSteps.ShowPanel( panel );

        VectorExportTests.Populate( session );
        Assert.True( panel.IsDrawing );

        session.Execute( command );
        Assert.Equal( 1, dialogs.Calls );
        Assert.False( panel.IsInkVisible );
        var work = session.VectorWork;
        if ( replace )
        {
            session.Restore( session.Snapshot );
        }
        else
        {
            panel.HideOverlay( );
        }

        var notice = session.Controller.State.Notices.Text;
        pending.SetResult( directory.File( "Late." + dialogs.Extension ) );
        await work;

        Assert.False( panel.IsInkVisible );
        var files = Directory.GetFiles( directory.Root, "Late*" );
        if ( replace )
        {
            Assert.Empty( files );
            Assert.Equal( notice, session.Controller.State.Notices.Text );
        }
        else
        {
            Assert.Equal( command == CommandNames.SaveScenePdf ? 1 : 2, files.Length );
        }
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.SaveScenePdf )]
    [InlineData( CommandNames.ExportSvgPage )]
    public async Task CancelingDialogRestoresDrawThroughTheExistingReadinessBarrier( string command )
    {
        using var directory = new PreviewTemporaryDirectory( );

        using var session = new PreviewSession( );

        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );

        var dialogs = new VectorExportTests.ExportDialogs { Pending = pending };

        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        PreviewTestSteps.ShowPanel( panel );

        session.AddTestScene( );

        session.Execute( command );
        Assert.Equal( 1, dialogs.Calls );
        Assert.False( panel.IsInkVisible );
        pending.SetResult( null );
        await session.VectorWork;
        EditingTestHost.Pump( );

        Assert.True( panel.IsDrawing );
        Assert.Empty( Directory.GetFiles( directory.Root, "*.pdf" ) );
        Assert.Empty( Directory.GetFiles( directory.Root, "*.svg" ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ExpiryOrDisposalRejectsALateDialogResponse( bool dispose )
    {
        using var directory = new PreviewTemporaryDirectory( );

        var time = new ReadinessTestTime( );

        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );

        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );

        var dialogs = new VectorExportTests.ExportDialogs { Pending = pending };

        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        PreviewTestSteps.ShowPanel( panel );

        session.Execute( CommandNames.SaveScenePdf );
        Assert.Equal( 1, dialogs.Calls );
        var work = session.VectorWork;
        if ( dispose )
        {
            panel.Dispose( );
        }
        else
        {
            time.Advance( Timing.ExportDeadlineMilliseconds );
            EditingTestHost.Pump( );
            Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Export ) );
        }

        pending.SetResult( directory.File( "Expired.pdf" ) );
        await work;

        Assert.False( File.Exists( directory.File( "Expired.pdf" ) ) );
        Assert.Equal( 0, time.ActiveTimers );
    }

    private static class Timing
    {
        internal const int ExportDeadlineMilliseconds = 30_001;
    }
}
