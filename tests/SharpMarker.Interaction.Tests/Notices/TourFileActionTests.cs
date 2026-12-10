using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TourFileActionTests
{
    [Theory]
    [InlineData( CommandNames.SaveCanvasPng, typeof( ExportCanvas ) )]
    [InlineData( CommandNames.CopyCanvasPng, typeof( ExportCanvas ) )]
    [InlineData( CommandNames.CopyAndSaveCanvasPng, typeof( ExportCanvas ) )]
    [InlineData( CommandNames.SaveAnnotatedScreenPng, typeof( ExportCanvas ) )]
    [InlineData( CommandNames.CopyAnnotatedScreenPng, typeof( ExportCanvas ) )]
    [InlineData( CommandNames.ReviewCanvasPng, typeof( StartReviewPreparation ) )]
    [InlineData( CommandNames.ReviewAnnotatedScreenPng, typeof( StartReviewPreparation ) )]
    [InlineData( CommandNames.SaveScenePdf, typeof( SavePdf ) )]
    [InlineData( CommandNames.SaveBoardPdf, typeof( SavePdf ) )]
    [InlineData( CommandNames.SaveAllScenesPdf, typeof( SavePdf ) )]
    [InlineData( CommandNames.SaveBoardMarkdown, typeof( SaveBoardMarkdown ) )]
    [InlineData( CommandNames.ExportSvgPage, typeof( SaveSvg ) )]
    [InlineData( CommandNames.ExportSvgBoard, typeof( SaveSvg ) )]
    [InlineData( CommandNames.ExportReplayMp4, typeof( SaveReplay ) )]
    [InlineData( CommandNames.ExportReplayGif, typeof( SaveReplay ) )]
    [InlineData( CommandNames.CopyShapes, typeof( CopyShapes ) )]
    [InlineData( CommandNames.CutShapes, typeof( CopyShapes ) )]
    [InlineData( CommandNames.CopyShapesImage, typeof( CopyShapes ) )]
    [InlineData( CommandNames.PasteShapes, typeof( ReadPaste ) )]
    [InlineData( CommandNames.PasteAsNotes, typeof( ReadPaste ) )]
    [InlineData( CommandNames.PasteImageScene, typeof( ClipboardRead ) )]
    [InlineData( CommandNames.InsertImageObject, typeof( InsertImageFile ) )]
    [InlineData( CommandNames.ImportImageScene, typeof( OpenFileDialog ) )]
    [InlineData( CommandNames.ImportPdf, typeof( ImportPdfFile ) )]
    [InlineData( CommandNames.CaptureRegionObject, typeof( CaptureBackground ) )]
    [InlineData( CommandNames.RetryImageObject, typeof( LoadImage ) )]
    [InlineData( CommandNames.RetrySceneImage, typeof( LoadImage ) )]
    [InlineData( CommandNames.SaveSession, typeof( SaveSession ) )]
    [InlineData( CommandNames.SaveSanitizedCopy, typeof( EnableTextInput ) )]
    [InlineData( SessionFileAction.New, typeof( SessionFileRequest ) )]
    [InlineData( SessionFileAction.Open, typeof( SessionFileRequest ) )]
    [InlineData( SessionFileAction.SaveAs, typeof( SessionFileRequest ) )]
    [InlineData( SessionFileAction.Rename, typeof( SessionFileRequest ) )]
    [InlineData( SessionFileAction.ForgetRecent, typeof( SessionFileRequest ) )]
    [InlineData( SessionFileAction.Sanitized, typeof( SessionFileRequest ) )]
    [InlineData( SessionFileAction.Home, typeof( SessionFileRequest ) )]
    [InlineData( SessionFileAction.Info, typeof( SessionFileRequest ) )]
    [InlineData( SessionFileAction.Clear, typeof( SessionFileRequest ) )]
    [InlineData( SessionFileAction.RemoveDamagedCopies, typeof( SessionFileRequest ) )]
    [InlineData( SessionFileAction.RestoreRecent, typeof( SessionFileRequest ) )]
    public void FileAndImageActionsRequireLeavingPractice( object action, Type effect )
    {
        var time = new ManualTimeProvider( );
        var session = action is CommandNames.RetryImageObject ? ImageEditingTests.ImageSession( ) : null;
        var app = new InteractionRuntime( new( ), time, new TestTextLayout( ), new( 1000, 700 ), session );
        app.ConfigureSessions( new( "Lecture", FileOperationsAvailable: true ) );
        app.RegionPicking.DirectCapture = true;
        if ( session is null )
        {
            Draw( app, 400 );
            Draw( app, 500 );
        }

        app.Execute( CommandNames.ReplayTour );
        var practice = app.State.Session;

        var refused = Run( app, action );

        Assert.Empty( refused.Effects );
        Assert.Same( practice, app.State.Session );
        Assert.Contains( "Skip tour", app.State.Notices.Text );

        app.Handle( new KeyEvent( 0, KeyCode.Escape, "", true, false, Modifiers.Shift ) );
        Prepare( app, action );
        var accepted = Run( app, action );
        if ( action is CommandNames.ExportReplayMp4 or CommandNames.ExportReplayGif )
        {
            accepted = app.Handle( new KeyEvent( 0, KeyCode.Enter, "", true, false, Modifiers.None ) );
        }

        Assert.Contains( accepted.Effects, item => item.GetType( ) == effect );
    }

    [Theory]
    [InlineData( false, "Close review first · Choose Skip tour before using this action." )]
    [InlineData( true, "请先关闭预览 · 请先选择“跳过导览”，再执行此操作。" )]
    public void ARegionScreenshotCanBeDeliveredButCannotBeAddedToPractice( bool chinese, string footer )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var app = new InteractionRuntime( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 1000, 700 ), uiText: text );
        var original = app.State.Scene.Id;
        app.Execute( CommandNames.ReplayTour );
        OpenRegionReview( app );
        var board = app.Build( ).Single( node => node.Key.Owner == "review:board" ).Bounds.Center;

        var insert = app.Handle( new PointerButton( 0, board, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 0, board, MouseButton.Left, false, Modifiers.None ) );

        Assert.Empty( insert.Effects );
        var status = app.Build( ).Single( node => node.Key.Owner == "review:status" );
        Assert.Equal( footer, Assert.IsType<WidgetVisual>( status.Payload ).Label );

        var copy = app.Handle( new KeyEvent( 0, KeyCode.C, "c", true, false, Modifiers.Ctrl ) );
        var delivery = Assert.Single( copy.Effects.OfType<DeliverReview>( ) );
        app.Handle( new Completed( 0, delivery.Operation, OperationCompletion.Of( new OperationMessage( "Copied" ) ) ) );

        app.Handle( new KeyEvent( 0, KeyCode.Escape, "", true, false, Modifiers.Shift ) );
        OpenRegionReview( app );
        insert = app.Handle( new KeyEvent( 0, KeyCode.B, "b", true, false, Modifiers.None ) );

        Assert.Equal( original, Assert.Single( insert.Effects.OfType<InsertReviewedRegion>( ) ).Scene );
    }

    private static void OpenRegionReview( InteractionRuntime app )
    {
        var image = new ReviewImage( new byte[] { 1 }, default, 1, 1, WorkerNoticeId.ReviewRegion )
        {
            Region = new( null, app.State.Scene.Id, new( 0, 0, 1, 1 ), false )
        };

        app.State.Surfaces.Push( new ReviewSurface( new ReviewContext( app ), image ) );
    }

    [Fact]
    public void PracticeWaitsForAnOpenThatStillOwnsItsResultAfterHiding( )
    {
        var app = new InteractionRuntime( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 1000, 700 ) );
        app.ConfigureSessions( new( "Lecture", FileOperationsAvailable: true ) );
        var request = Assert.Single( app.Sessions.Request( SessionFileAction.Open, "Lecture" ).Effects.OfType<SessionFileRequest>( ) );
        var opened = Session.Create( "Opened" );

        app.Suspend( countTourHide: true );
        app.Onboarding.BeginShowing( );
        app.Execute( CommandNames.ReplayTour );

        Assert.Null( app.Onboarding.SessionBeforePractice );

        var resolved = new SessionFileResolved( opened, true, true, "Opened" );
        app.Handle( new Completed( 0, request.Operation, OperationCompletion.Of( resolved ) ) );

        Assert.Same( opened.Document, app.Onboarding.SessionBeforePractice?.Document );
    }

    [Fact]
    public void PracticeWaitsForAPasteAndRestoresThePastedImageAfterSkip( )
    {
        var app = new InteractionRuntime( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 1000, 700 ) );
        var original = app.State.Scene.Id;
        var source = ImageEditingTests.ImageSession( ).Document;
        var image = Assert.IsType<ImageShape>( Assert.Single( source.Active.Shapes ) );
        var asset = source.Assets[image.Asset];
        var request = Assert.Single( app.Execute( CommandNames.PasteShapes ).Effects.OfType<ReadPaste>( ) );
        var result = new PastedShapes( request.Scene, [image], [new( asset, new byte[asset.Bytes] )], asset.Id.Sha256Hex );

        app.Execute( CommandNames.ReplayTour );

        Assert.Equal( original, app.State.Scene.Id );
        Assert.Null( app.Onboarding.SessionBeforePractice );

        app.Handle( new Completed( 0, request.Operation, OperationCompletion.Of<ShapeClipboardResult>( result ) ) );

        var saved = app.Onboarding.SessionBeforePractice;
        Assert.NotNull( saved );
        Assert.Equal( original, saved.Document.Active.Id );
        Assert.Equal( image.Asset, Assert.IsType<ImageShape>( Assert.Single( saved.Document.Active.Shapes ) ).Asset );
        Assert.Empty( app.State.Scene.Shapes.OfType<ImageShape>( ) );

        app.Handle( new KeyEvent( 0, KeyCode.Escape, "", true, false, Modifiers.Shift ) );

        Assert.Same( saved.Document, app.State.Session.Document );
    }

    private static Outcome Run( InteractionRuntime app, object action )
    {
        if ( action is SessionFileAction file )
        {
            return app.Sessions.Request( file, "Lecture" );
        }

        return app.Execute( ( string ) action );
    }

    private static void Prepare( InteractionRuntime app, object action )
    {
        if ( action is CommandNames.RetrySceneImage )
        {
            var import = Assert.Single( app.Execute( CommandNames.ImportImageScene ).Effects.OfType<OpenFileDialog>( ) );
            var asset = new AssetInfo( new( new string( 'c', 64 ) ), "image/png", 1, 1, 1 );
            app.Handle( new Completed( 0, import.Operation, OperationCompletion.Of( new ImportedImage( asset, new byte[] { 1 }, "Image" ) ) ) );
        }

        if ( action is CommandNames.RetryImageObject or CommandNames.CopyShapes or CommandNames.CutShapes or CommandNames.CopyShapesImage )
        {
            app.Execute( CommandNames.EnterSelectMode );
            app.Execute( CommandNames.SelectAllObjects );
        }
    }

    private static void Draw( InteractionRuntime app, float y )
    {
        app.Handle( new PointerButton( 0, new( 100, y ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 0, new( 200, y ), PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 0, new( 200, y ), MouseButton.Left, false, Modifiers.None ) );
    }
}
