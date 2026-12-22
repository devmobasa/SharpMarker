using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ResultDeliveryTests
{
    [Theory]
    [InlineData( false, "feedback" )]
    [InlineData( false, "saved" )]
    [InlineData( false, "failure" )]
    [InlineData( true, "feedback" )]
    [InlineData( true, "saved" )]
    [InlineData( true, "failure" )]
    public void RepeatedHelperFeedbackKeepsAnUnrelatedResult( bool savedResult, string completion )
    {
        var s = ResultButtonTests.Draw( Scenario.StartCanvas( ) );
        s.App.ReportWorkerNotice( new FixedWorkerNotice( WorkerNoticeId.ClipboardHelperMissing ) );
        s.Command( CommandNames.ClearCanvas );
        if ( savedResult )
        {
            Saved( s, new OperationMessage( "Saved earlier.png", SavedPath: "/private/earlier.png" ) );
        }

        var original = Assert.Single( s.App.State.Surfaces.Items.OfType<NoticeToastSurface>( ) );
        var missing = new FixedWorkerNotice( WorkerNoticeId.ClipboardHelperMissing );
        if ( completion == "saved" )
        {
            Saved( s, new OperationMessage( missing, savedPath: "/private/later.png" ) );
        }
        else if ( completion == "failure" )
        {
            var admission = s.App.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
            var request = new ExportCanvas( admission.Id, s.Session, s.Scene.Id, false, false );
            s.Complete( request, request.Fail( missing ) );
        }
        else
        {
            s.App.ReportWorkerNotice( missing );
        }

        Assert.Same( original, Assert.Single( s.App.State.Surfaces.Items.OfType<NoticeToastSurface>( ) ) );
        Assert.Contains( "wl-clipboard", s.App.State.Notices.Text, StringComparison.Ordinal );
        if ( completion == "saved" )
        {
            Assert.Equal( "Copy path", ResultButtonTests.Action( s, "Copy path" ).Label );
            Assert.Equal( "Open folder", ResultButtonTests.Action( s, "Open folder" ).Label );
        }

        if ( !savedResult )
        {
            Assert.Equal( "Cleared 1 drawing · Ctrl+Z to undo", ResultButtonTests.Message( s ) );
            ResultButtonTests.Click( s, "Undo" );
            Assert.Single( s.Scene.Shapes );
        }
    }

    [Theory]
    [InlineData( WorkerNoticeId.RecorderMissing, "gpu-screen-recorder" )]
    [InlineData( WorkerNoticeId.FfmpegMissing, "ffmpeg" )]
    [InlineData( WorkerNoticeId.VideoEncoderMissing, "H.264" )]
    [InlineData( WorkerNoticeId.RecognitionEngineMissing, "Tesseract" )]
    [InlineData( WorkerNoticeId.PopplerMissing, "Poppler" )]
    [InlineData( WorkerNoticeId.ClipboardHelperMissing, "wl-clipboard" )]
    [InlineData( WorkerNoticeId.NotificationHelperMissing, "notify-send" )]
    public void MissingHelpersOfferSetupOncePerShowingAndRetainTheLink( WorkerNoticeId missing, string program )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.ImportImageScene );
        var request = Assert.Single( s.Effects.OfType<OpenFileDialog>( ) );
        s.Complete( request, request.Fail( missing ) );
        Assert.Contains( program, ResultButtonTests.Message( s ), StringComparison.Ordinal );
        var check = ResultButtonTests.Action( s, "Setup check" );
        ResultButtonTests.Click( s, "Setup check" );
        var launch = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "diagnostics", launch.Section );
        s.Complete( launch, new OperationMessage( "" ) );
        s.Effects.Clear( );
        s.Command( CommandNames.ImportImageScene );
        request = Assert.Single( s.Effects.OfType<OpenFileDialog>( ) );
        s.Complete( request, request.Fail( missing ) );
        Assert.False( s.App.NoticeToastShown );
        Assert.Contains( program, s.App.State.Notices.Text, StringComparison.Ordinal );
        Assert.Equal( "diagnostics", Assert.Single( check.Run( ).Effects.OfType<LaunchConfigurator>( ) ).Section );
        s.App.Suspend( );
        s.Effects.Clear( );
        s.Command( CommandNames.ImportImageScene );
        request = Assert.Single( s.Effects.OfType<OpenFileDialog>( ) );
        s.Complete( request, request.Fail( missing ) );
        Assert.True( s.App.NoticeToastShown );
    }

    [Fact]
    public void FrozenScreenOffersGoLiveAndALatePressCannotFreezeAgain( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.ToggleFreeze );
        var request = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var asset = new AssetId( new string( 'a', 64 ) );
        s.Complete( request, new FrozenCaptured( s.Scene.Id, new( asset, true ), new byte[] { 1 } ) );
        Assert.Contains( "Screen frozen", ResultButtonTests.Message( s ), StringComparison.Ordinal );
        var live = ResultButtonTests.Action( s, "Go live" );
        ResultButtonTests.Click( s, "Go live" );
        Assert.Null( s.App.State.Viewport.Frozen );
        var late = live.Run( );
        Assert.Empty( late.Effects );
        Assert.False( s.App.State.Freeze.HeldByUser );
        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ARepeatedClipboardFailureDoesNotRepeatTheSavedFileToast( bool partialFailure )
    {
        var s = Scenario.StartCanvas( );
        for ( var attempt = 0; attempt < 2; attempt++ )
        {
            var admission = s.App.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
            var request = new ExportCanvas( admission.Id, s.Session, s.Scene.Id, false, false );
            var missing = new FixedWorkerNotice( WorkerNoticeId.ClipboardHelperMissing );
            var name = $"drawing-{attempt}.png";
            var notice = new CaptureDeliveredNotice( new CaptureSavedNotice( name ), true, false ) { ClipboardFailure = missing };
            var path = Path.Combine( "/private", name );
            OperationCompletion<OperationMessage> completion;
            if ( partialFailure )
            {
                completion = new OperationFailure( notice ) { SavedPath = path };
            }
            else
            {
                completion = new OperationMessage( notice, savedPath: path );
            }

            s.Complete( request, completion );

            if ( attempt == 0 )
            {
                Assert.Equal( "Setup check", ResultButtonTests.Action( s, "Setup check" ).Label );
                Assert.Equal( "Open folder", ResultButtonTests.Action( s, "Open folder" ).Label );
                var first = s.App.State.Operations.History[0];
                Assert.Equal( "Setup check", first.First?.Label );
                Assert.Equal( path, Assert.IsType<OpenFolder>( Assert.Single( first.Second!.Run( ).Effects ) ).File );
                s.Advance( 9000 );
            }
            else
            {
                var latest = s.App.State.Operations.History[0];
                Assert.Equal( partialFailure ? ActivityState.Failed : ActivityState.Done, latest.State );
                AssertFileActions( latest, path );
            }
        }

        Assert.False( s.App.NoticeToastShown );
        Assert.Contains( "wl-clipboard", s.App.State.Notices.Text, StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ClipboardWriterFailureKeepsActionsOnlyForConfirmedFiles( bool confirmed )
    {
        var s = Scenario.StartCanvas( );
        var admission = s.App.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
        var request = new ExportCanvas( admission.Id, s.Session, s.Scene.Id, false, false );
        const string Path = "/private/retained.png";
        WorkerNotice file = confirmed ? new CaptureSavedNotice( "retained.png" ) : new ScreenshotDurabilityUnconfirmedNotice( "flush" );
        var notice = new CaptureDeliveredNotice( file, true, false );
        var failure = new OperationFailure( notice ) { SavedPath = confirmed ? Path : null };
        s.App.Tell( "Previous message" );

        s.Complete( request, failure );

        var entry = s.App.State.Operations.History[0];
        Assert.Equal( admission.Id, entry.Id );
        Assert.Equal( ActivityState.Failed, entry.State );
        Assert.False( s.App.NoticeToastShown );

        s.Command( CommandNames.ShowLastNotice );

        Assert.Equal( "Previous message", s.App.State.Notices.Text );
        if ( confirmed )
        {
            AssertFileActions( entry, Path );
        }
        else
        {
            Assert.Null( entry.First );
            Assert.Null( entry.Second );
        }
    }

    private static void AssertFileActions( ActivityEntry entry, string path )
    {
        Assert.NotNull( entry.First );
        Assert.NotNull( entry.Second );
        Assert.Equal( "Copy path", entry.First.Label );
        Assert.Equal( "Open folder", entry.Second.Label );
        Assert.Equal( path, Assert.IsType<OpenFolder>( Assert.Single( entry.Second.Run( ).Effects ) ).File );
        Assert.Equal( path, Assert.IsType<ClipboardWrite>( Assert.Single( entry.First.Run( ).Effects ) ).Text );
    }

    private static void Saved( Scenario s, OperationMessage message )
    {
        var admission = s.App.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
        var request = new ExportCanvas( admission.Id, s.Session, s.Scene.Id, false, false );
        s.Complete( request, message );
    }
}
