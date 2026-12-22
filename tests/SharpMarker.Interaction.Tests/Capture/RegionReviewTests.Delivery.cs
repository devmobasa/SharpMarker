using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RegionReviewTests
{
    [Theory]
    [InlineData( false, "Copying screenshot…" )]
    [InlineData( true, "Copying screenshot — closes when done" )]
    public void ClipboardDeliveryShowsTheLaunchExitPolicyInItsProgressLabel( bool exit, string label )
    {
        var s = Scenario.Start( );
        s.App.CaptureExitOverride = exit;
        s.Command( CommandNames.CaptureClipboardFull );

        var request = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        s.Send( new AcquisitionFinished( 0, request.Operation ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: var text } && text == label );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ASuccessfulReviewDeliveryHonorsItsCaptureExitDecision( bool exit )
    {
        var s = Review( )
            .Key( TestKeys.CtrlC );

        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        s.Complete( delivery, new OperationMessage( "Copied screenshot", exit ) );

        Assert.Equal( exit ? 1 : 0, s
            .Effects.OfType<Exit>( )
            .Count( ) );

        Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
    }

    [Fact]
    public void ConfirmedFileWithClipboardFailureLeavesTheReviewAvailableForRetry( )
    {
        var s = Review( )
            .Key( TestKeys.CtrlC );

        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        var notice = new CaptureDeliveredNotice( new CaptureSavedNotice( "crop.png" ), true, false )
        { ClipboardFailure = WorkerNoticeId.ClipboardHelperMissing };

        s.Complete( delivery, new OperationFailure( notice ) { SavedPath = "/private/crop.png" } );

        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );

        s.Advance( 9000 )
            .Key( TestKeys.CtrlC );

        Assert.Equal( 2, s.Effects.OfType<DeliverReview>( ).Count( ) );
    }

    [Fact]
    public void CanceledReviewDeliveryCannotCloseTheOverlayWhenItsLateCaptureSucceeds( )
    {
        var s = Review( )
            .Key( TestKeys.CtrlC );

        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        s.Key( TestKeys.Escape );
        s.Complete( delivery, new OperationMessage( "Copied screenshot", true ) );

        Assert.Empty( s.Effects.OfType<Exit>( ) );
    }

    private static Scenario Pick( AppConfig? config = null, string command = CommandNames.CaptureRegionInteractive, Session? session = null )
    {
        var s = Scenario.Start( config, session );
        s.App.DirectCapture = true;
        s.Command( command );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Frozen, true ), new byte[] { 1 } ) );

        return s
            .Press( 100, 120 )
            .Move( 500, 420 )
            .Release( );
    }

    internal static Scenario Review( bool drawings = false, Session? session = null, int width = 800, int height = 600 )
    {
        var s = Pick( session: session );
        var preparation = Assert.Single( s.Effects.OfType<PrepareRegionReview>( ) );
        var annotated = new ReviewImage( new byte[] { 3 }, new byte[] { 4 }, width, height, new DiagnosticWorkerNotice( "Drawings" ) );

        return s.Complete( preparation,
            new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, width, height, new DiagnosticWorkerNotice( "Region" ) )
            {
                Region = new( annotated, s.Scene.Id, new( 100, 120, 500, 420 ), drawings )
            } );
    }

    [Fact]
    public void ARefusedBoardImportKeepsTheLargeCaptureAvailableForTrimmingAndCopy( )
    {
        var s = Review( width: 7680, height: 4320 )
            .Key( TestKeys.B );

        var insert = Assert.Single( s.Effects.OfType<InsertReviewedRegion>( ) );
        s.Complete( insert, insert.Fail( "Image not added: the image exceeds the 16 megapixel or 16384 pixel edge limit" ) );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        Assert.Contains( s.App.Build( ),
            node => node.Payload is WidgetVisual { Label: var text } && text.Contains( "16 megapixel", StringComparison.Ordinal ) );

        s
            .Key( TestKeys.CtrlShiftLeft )
            .Key( TestKeys.CtrlC );

        Assert.Equal( new PixelCrop( 0, 0, 7670, 4320 ), Assert.Single( s.Effects.OfType<DeliverReview>( ) )
            .Crop );
    }

    [Fact]
    public void BoardPublicationBudgetRefusalKeepsReviewAndSuccessClosesItOnlyAfterPublication( )
    {
        var session = Session.Create( );
        var shapes = Enumerable
            .Range( 1, 4 )
            .Select( number => new ImageShape
            {
                Id = ShapeId.New( ),
                Asset = new( number.ToString( "x64" ) ),
                Placement = new( default, 0 ),
                Size = new( 1, 1 ),
                Style = session.Tools.StyleFor( Tool.Image )
            } )
            .ToImmutableArray( );

        session = session with
        {
            Document = session.Document with
            {
                Scenes = [session.Document.Active with { Shapes = [.. shapes] }],
                Assets = shapes.ToImmutableDictionary( shape => shape.Asset,
                    shape => new AssetInfo( shape.Asset, "image/png", 1, 1, 32L * 1024 * 1024 ) )
            }
        };

        var s = Review( session: session )
            .Key( TestKeys.B );

        var request = Assert.Single( s.Effects.OfType<InsertReviewedRegion>( ) );
        var asset = new AssetId( new string( 'f', 64 ) );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset,
            Placement = new( default, 0 ),
            Size = new( 400, 300 ),
            Style = session.Tools.StyleFor( Tool.Image )
        };

        s.Complete( request,
            new PastedShapes( s.Scene.Id, [image], [new( new( asset, "image/png", 400, 300, 1 ), new byte[] { 1 } )], "review", "Capture region",
                ObjectPlacement.Exact, PasteOrigin.Capture ) );

        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        Assert.Equal( 4, s.Scene.Shapes.Length );
        Assert.Contains( "budget", s.DisplayText( ), StringComparison.Ordinal );
        s.Key( TestKeys.CtrlS );
        Assert.Single( s.Effects.OfType<DeliverReview>( ) );

        var success = Review( )
            .Key( TestKeys.B );

        var accepted = Assert.Single( success.Effects.OfType<InsertReviewedRegion>( ) );
        Assert.Contains( TestSurfaceNames.Review, success.Surfaces );
        success.Complete( accepted,
            new PastedShapes( success.Scene.Id, [image], [new( new( asset, "image/png", 400, 300, 1 ), new byte[] { 1 } )], "review", "Capture region",
                ObjectPlacement.Exact, PasteOrigin.Capture ) );

        Assert.DoesNotContain( TestSurfaceNames.Review, success.Surfaces );
        Assert.Single( success.Scene.Shapes );
        Assert.Equal( 1, success.UndoCount );
    }

    [Fact]
    public void CancelingBoardImportRetainsItsCropAndWaitsForCompletionBeforeAllowingRetry( )
    {
        var s = Review( )
            .Key( TestKeys.CtrlAltDown )
            .Key( TestKeys.B )
            .Key( TestKeys.Escape )
            .Key( TestKeys.CtrlS );

        var request = Assert.Single( s.Effects.OfType<InsertReviewedRegion>( ) );
        Assert.Contains( s.Effects.OfType<CancelOperation>( ), effect => effect.Operation == request.Operation );
        Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
        s.Complete( request, request.Fail( "Operation canceled" ) );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
        s.Key( TestKeys.CtrlS );
        Assert.Equal( new PixelCrop( 0, 1, 800, 600 ), Assert.Single( s.Effects.OfType<DeliverReview>( ) )
            .Crop );
    }

    [Theory]
    [InlineData( TestKeys.CtrlC )]
    [InlineData( TestKeys.CtrlS )]
    [InlineData( TestKeys.Enter )]
    [InlineData( TestKeys.B )]
    public void UnavailableDrawingsLeaveEveryRawDestinationUsableAndTheToggleDisabled( string action )
    {
        var s = Pick( );
        s.Complete( Assert.Single( s.Effects.OfType<PrepareRegionReview>( ) ),
            new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 800, 600, new DiagnosticWorkerNotice( "Region" ) )
            {
                Region = new( null!, s.Scene.Id, new( 100, 120, 500, 420 ), true )
            } );

        var toggle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "review:include drawings" );

        Assert.True( toggle.Payload is WidgetVisual { Enabled: false, Checked: false } );
        s
            .Key( TestKeys.D )
            .Press( toggle.Bounds.Center.X, toggle.Bounds.Center.Y )
            .Release( )
            .Key( action );

        var bytes = action == TestKeys.B
            ? Assert.Single( s.Effects.OfType<InsertReviewedRegion>( ) )
                .Png
            : Assert.Single( s.Effects.OfType<DeliverReview>( ) ).Png;

        Assert.Equal( new byte[] { 1 }, bytes.ToArray( ) );
    }

    [Fact]
    public void ReviewTakesThePickedFrozenPixelsBeforeReleasingThemAndDoesNotDeliverYet( )
    {
        var s = Pick( );
        var request = Assert.Single( s.Effects.OfType<PrepareRegionReview>( ) );
        Assert.Equal( (Frozen, new Rect2( 100, 120, 500, 420 ), true), (request.Frozen, request.Region, request.IncludeDrawings) );
        Assert.True( s.Effects.IndexOf( request ) < s.Effects.FindLastIndex( effect => effect is ClearFrozenAsset ) );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );
        Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
    }

    [Theory]
    [InlineData( CommandNames.CaptureSelection )]
    [InlineData( CommandNames.CaptureFileSelection )]
    [InlineData( CommandNames.CaptureClipboardSelection )]
    [InlineData( CommandNames.CaptureFileRegion )]
    [InlineData( CommandNames.CaptureClipboardRegion )]
    public void ByDefaultEveryNativeRegionScreenshotReviewsAndSnapshotsTheToggleDefault( string command )
    {
        var s = Pick( command: command );
        Assert.True( Assert.Single( s.Effects.OfType<PrepareRegionReview>( ) )
            .IncludeDrawings );

        Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );
    }

    [Fact]
    public void TheDefaultRegionSaveKeyOpensReviewBeforeAnyDelivery( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        s.PressDefaultKey( CommandNames.CaptureFileSelection, "Ctrl+Shift+S" );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Frozen, true ), new byte[] { 1 } ) );
        s.Key( TestKeys.CtrlA );
        Assert.Single( s.Effects.OfType<PrepareRegionReview>( ) );
        Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );
    }

    [Fact]
    public void ThePaletteFindsRegionReviewByWayscribersInteractiveName( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "interactive" );

        Assert.Contains( s.App.Build( ),
            node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Label: "Capture region with review" } );

        s.App.DirectCapture = true;
        s.Key( TestKeys.Enter );
        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
    }

    [Theory]
    [InlineData( "move" )]
    [InlineData( "selection:se" )]
    [InlineData( "selection:bend" )]
    public void TheDefaultRegionKeyRefusesDuringSelectionEditsAndKeepsTheirResult( string gesture )
    {
        var s = Scenario
            .Start( )
            .Command( gesture == "selection:bend" ? "enter_arrow_mode" : "enter_rectangle_mode" )
            .Command( CommandNames.ArrowStyleCurved )
            .Press( 200, 200 )
            .Move( 400, 300 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        s.App.DirectCapture = true;
        var before = s.Scene.Shapes[0];
        var point = gesture == "move"
            ? new Point2( 200, 250 )
            : s
                .App.Build( )
                .Single( node => node.Key.Owner == gesture ).Bounds.Center;

        s
            .Press( point.X, point.Y )
            .Move( point.X + 35, point.Y + 25 );

        var held = s.App.Router.Captured;
        Assert.NotNull( held );
        s.Key( "Ctrl+Shift+S" );
        Assert.Equal( held, s.App.Router.Captured );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        s
            .Move( point.X + 70, point.Y + 50 )
            .Release( );

        Assert.NotEqual( before, s.Scene.Shapes[0] );
        Assert.Equal( 2, s.UndoCount );
    }

    [Theory]
    [InlineData( TestSurfaceNames.Text )]
    [InlineData( TestSurfaceNames.Menu )]
    [InlineData( TestSurfaceNames.Picker )]
    [InlineData( TestSurfaceNames.Palette )]
    public void TheDefaultRegionKeyRespectsModalAndTextOwnership( string surface )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        switch ( surface )
        {
            case "text":
                s
                    .Command( CommandNames.EnterTextMode )
                    .Press( 200, 200 )
                    .Release( )
                    .Text( "keep me" );

                break;
            case "menu":
                s
                    .Press( 300, 300, button: MouseButton.Right )
                    .Release( button: MouseButton.Right );

                break;
            case "picker":
                var chip = s
                    .App.Build( )
                    .Single( node => node.Key.Owner == "toolbar:picker" ).Bounds.Center;

                s
                    .Press( chip.X, chip.Y )
                    .Release( );

                break;
            default:
                s.Command( CommandNames.OpenCommandPalette );

                break;
        }

        Assert.Contains( surface, s.Surfaces );
        s.Key( "Ctrl+Shift+S" );
        Assert.Contains( surface, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        if ( surface == "text" )
        {
            s.Key( TestKeys.Escape );
            Assert.Equal( "keep me", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
                .Text );
        }
    }

    [Theory]
    [InlineData( TestKeys.CtrlC, true, null )]
    [InlineData( TestKeys.CtrlS, false, null )]
    [InlineData( TestKeys.Enter, false, "both" )]
    public void ActionsDeliverOnlyTheirDestinationAndTheCurrentTrim( string key, bool clipboard, string? sink )
    {
        var s = Review( )
            .Key( TestKeys.CtrlAltRight )
            .Key( TestKeys.CtrlShiftLeft )
            .Key( key );

        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        Assert.Equal( (clipboard, sink, new PixelCrop( 1, 0, 790, 600 )), (delivery.Clipboard, delivery.Sink, delivery.Crop) );
        Assert.Equal( new byte[] { 1 }, delivery.Png.ToArray( ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "789 × 600 px of 800 × 600 · Region" } );
    }

    [Fact]
    public void DrawingsToggleChangesPreviewAndEveryDestinationWithoutChangingTheCrop( )
    {
        var s = Review( )
            .Key( TestKeys.CtrlAltDown )
            .Key( TestKeys.D );

        var preview = Assert.IsType<ReviewVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "review:image" )
            .Payload );

        Assert.Equal( new byte[] { 4 }, preview.Preview.ToArray( ) );
        s.Key( TestKeys.B );
        var insert = Assert.Single( s.Effects.OfType<InsertReviewedRegion>( ) );
        Assert.Equal( new byte[] { 3 }, insert.Png.ToArray( ) );
        Assert.Equal( new PixelCrop( 0, 1, 800, 600 ), insert.Crop );
        Assert.Equal( new Rect2( 100, 120.5f, 500, 420 ), insert.Bounds );
        Assert.Equal( s.Scene.Id, insert.Scene );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
    }
}
