using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ImageEditingTests
{
    [Fact]
    public void CropPreviewShowsTheCutAwayPixels( )
    {
        var s = Scenario
            .Start( session: ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.CropImage );

        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "image-crop:nw" ).Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( grip.X + 50, grip.Y + 25 )
            .Release( );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "image-crop:cut-away" );
    }

    [Fact]
    public void ImagePropertiesOfferRetryWithoutChangingOrDuplicatingTheObject( )
    {
        var s = Scenario
            .Start( session: ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.OpenSelectionProperties );

        var before = s.Scene;
        var retry = Assert.Single( s
            .App.Build( )
            .Where( node => node.Key.Owner == "properties:retry_image_object" ) );

        s
            .Press( retry.Bounds.Center.X, retry.Bounds.Center.Y )
            .Release( );

        var request = Assert.Single( s.Effects.OfType<LoadImage>( ) );
        Assert.Equal( before.Id, request.Scene );
        Assert.Same( before, s.Scene );
        Assert.Equal( 0, s.UndoCount );
    }

    [Theory]
    [InlineData( CommandNames.DeleteSelected )]
    [InlineData( CommandNames.DuplicateSelected )]
    [InlineData( CommandNames.NudgeSelectionUp )]
    [InlineData( CommandNames.BringSelectionToFront )]
    [InlineData( CommandNames.SendSelectionToBack )]
    public void EditingCommandsCannotChangeTheCropTargetWhileItsDraftIsOpen( string command )
    {
        var s = Scenario
            .Start( session: ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.CropImage );

        var before = s.Scene;
        s.Command( command );
        Assert.Same( before, s.Scene );
        Assert.Contains( "image-crop", s.Surfaces );
        Assert.Equal( "Finish or cancel the crop", s.App.State.Notices.Text );
        Assert.Equal( 0, s.UndoCount );
    }

    [Theory]
    [InlineData( "se", Modifiers.None, 300, 150 )]
    [InlineData( "se", Modifiers.Shift, 300, 120 )]
    [InlineData( "e", Modifiers.None, 300, 100 )]
    public void ImageCornersKeepAspectUnlessShiftIsHeldAndEdgesStretchOneAxis( string grip, Modifiers mods, float width, float height )
    {
        var s = Scenario
            .Start( session: ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var handle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:" + grip ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X + 100, handle.Y + 20, mods )
            .Release( mods );

        var image = Assert.IsType<ImageShape>( s.Scene.Shapes[0] );
        Assert.InRange( image.Size.Width, width - .001f, width + .001f );
        Assert.InRange( image.Size.Height, height - .001f, height + .001f );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( new Size2( 200, 100 ), Assert.IsType<ImageShape>( s.Scene.Shapes[0] )
            .Size );
    }

    [Fact]
    public void CropPreviewEnterResetAndUndoKeepTheRemainingImagePixelsFixed( )
    {
        var s = Scenario
            .Start( session: ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.CropImage );

        var handle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "image-crop:nw" ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X + 50, handle.Y + 25 )
            .Release( );

        Assert.Equal( 0, s.UndoCount );
        var preview = Assert.IsType<ImageShape>( Assert.Single( s.App.State.Preview!.Shapes ) );
        Assert.Equal( new Rect2( 100, 50, 400, 200 ), preview.Crop );
        Assert.Equal( new Size2( 150, 75 ), preview.Size );
        Assert.Equal( new Point2( 350, 275 ), preview.Placement.Origin );
        s
            .Key( TestKeys.CtrlK )
            .Key( TestKeys.Escape );

        Assert.Contains( "image-crop", s.Surfaces );
        s.Key( TestKeys.Enter );
        Assert.Equal( preview, s.Scene.Shapes[0] );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.ResetImageCrop );
        var reset = Assert.IsType<ImageShape>( s.Scene.Shapes[0] );
        Assert.Null( reset.Crop );
        Assert.Equal( new Size2( 200, 100 ), reset.Size );
        Assert.Equal( new Point2( 300, 250 ), reset.Placement.Origin );
        Assert.Equal( 2, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( preview, s.Scene.Shapes[0] );
        s
            .Command( CommandNames.CropImage )
            .Key( TestKeys.Escape );

        Assert.Equal( preview, s.Scene.Shapes[0] );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void InsertImageRequestsTheDialogAndPublishesOneSelectedObjectInsteadOfAScene( )
    {
        var s = Scenario
            .Start( )
            .Move( 420, 350 )
            .Key( TestKeys.CtrlAltI );

        var dialog = Assert.Single( s.Effects.OfType<InsertImageFile>( ) );
        var scene = s.Scene.Id;
        var asset = new AssetInfo( new( new string( 'b', 64 ) ), "image/jpeg", 80, 40, 100 );
        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = new( 40, 20 ),
            Style = s.Session.Tools.StyleFor( Tool.Image ),
            Placement = default
        };

        s.Complete( dialog, new PastedShapes( scene, [shape], [new( asset, new byte[100] )], "file" ) );
        Assert.Equal( scene, s.Scene.Id );
        Assert.Single( s.Session.Document.Scenes );
        var inserted = Assert.IsType<ImageShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( new Point2( 400, 340 ), inserted.Placement.Origin );
        Assert.Contains( inserted.Id, s.App.State.Selection );
        Assert.Equal( 1, s.UndoCount );
        Assert.DoesNotContain( "shape-clipboard", s.Surfaces );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
        Assert.Contains( asset.Id, s.Session.Document.Assets.Keys );
    }

    [Fact]
    public void DoubleClickAnImageEntersCropAndLockedImagesCannotEnterIt( )
    {
        var s = Scenario
            .Start( session: ImageSession( ) )
            .Command( CommandNames.EnterSelectMode );

        s
            .Press( 400, 300 )
            .Release( )
            .Press( 400, 300 )
            .Release( );

        Assert.Contains( "image-crop", s.Surfaces );
        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.LockSelection )
            .Command( CommandNames.CropImage );

        Assert.DoesNotContain( "image-crop", s.Surfaces );
        Assert.Contains( "locked", s.App.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
    }

    [Fact]
    public void InsertedImagesStayEntirelyVisibleWhenTheyFitTheViewport( )
    {
        // Just above the zoom pill, which holds the bottom-right corner.
        var s = Scenario
            .Start( size: new( 1280, 720 ) )
            .Move( 1270, 680 )
            .Key( TestKeys.CtrlAltI );

        var dialog = Assert.Single( s.Effects.OfType<InsertImageFile>( ) );
        var asset = new AssetInfo( new( new string( 'b', 64 ) ), "image/png", 200, 100, 100 );
        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = new( 200, 100 ),
            Placement = default,
            Style = s.Session.Tools.StyleFor( Tool.Image )
        };

        s.Complete( dialog, new PastedShapes( s.Scene.Id, [shape], [new( asset, new byte[100] )], "file", "Insert image", ObjectPlacement.Contained ) );
        var image = Assert.IsType<ImageShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( new Point2( 1080, 620 ), image.Placement.Origin );
        Assert.Equal( "Insert image", s
            .Session.Histories[s.Scene.Id]
            .Undo[^1].Label );
    }

    /// <summary>
    /// Capture region as image object picks its region over a verified frozen desktop, then asks the App for exactly that region of it; the
    /// object it adds keeps its place and is one undo step.
    /// </summary>
    [Fact]
    public void CaptureRegionObjectKeepsTheCapturedWorldRectangleAndOneUndoStep( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        s.Command( CommandNames.CaptureRegionObject );
        var freeze = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.True( freeze.RequireVerified );
        var frozen = new AssetId( new string( 'c', 64 ) );
        s.Complete( freeze, new FrozenCaptured( s.Scene.Id, new( frozen, true ), new byte[] { 1 } ) );
        s
            .Press( 80, 60 )
            .Move( 180, 110 )
            .Move( 280, 160 )
            .Release( );

        var capture = Assert.Single( s.Effects.OfType<CaptureRegionObject>( ) );
        Assert.Equal( (new Rect2( 80, 60, 280, 160 ), frozen), (capture.Region, capture.Frozen) );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        var asset = new AssetInfo( new( new string( 'b', 64 ) ), "image/png", 400, 200, 100 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = new( 200, 100 ),
            Placement = new( new( 80, 60 ), 0 ),
            Style = s.Session.Tools.StyleFor( Tool.Image )
        };

        s.Complete( capture, new PastedShapes( s.Scene.Id, [image], [new( asset, new byte[100] )], "region", "Capture region", ObjectPlacement.Exact ) );
        Assert.Equal( new Point2( 80, 60 ), Assert.IsType<ImageShape>( Assert.Single( s.Scene.Shapes ) )
            .Placement.Origin );

        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void StylingDuringCropFinishesItBeforeChangingTheImageAndChoosingAToolCancelsTheDraft( )
    {
        var s = Scenario
            .Start( session: ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.CropImage );

        var handle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "image-crop:nw" ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X + 50, handle.Y + 25 )
            .Release( );

        s.Command( CommandNames.SetSelectionOpacity, 0.5f );
        Assert.DoesNotContain( "image-crop", s.Surfaces );
        Assert.Equal( 2, s.UndoCount );
        var image = Assert.IsType<ImageShape>( s.Scene.Shapes[0] );
        Assert.Equal( new Rect2( 100, 50, 400, 200 ), image.Crop );
        Assert.Equal( 0.5f, image.Style.Opacity );
        s
            .Command( CommandNames.CropImage )
            .Command( CommandNames.EnterPenMode );

        Assert.DoesNotContain( "image-crop", s.Surfaces );
        Assert.Equal( image, s.Scene.Shapes[0] );
    }

    [Fact]
    public void EnterWithoutMovingCropHandlesDoesNotCreateHistory( )
    {
        var s = Scenario
            .Start( session: ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var original = s.Scene.Shapes[0];
        s
            .Command( CommandNames.CropImage )
            .Key( TestKeys.Enter );

        Assert.Equal( original, s.Scene.Shapes[0] );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void ImageAcquisitionRestoresTheCanvasBeforeDecodeCompletes( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlAltI );

        var dialog = Assert.Single( s.Effects.OfType<InsertImageFile>( ) );
        s.Send( new AcquisitionFinished( 0, dialog.Operation ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Adding image…" } );
        s
            .Press( 500, 400 )
            .Move( 580, 440 )
            .Release( );

        Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
        s
            .Key( TestKeys.CtrlK )
            .Key( TestKeys.Escape );

        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );
        s.Key( TestKeys.Escape );
        Assert.Single( s.Effects.OfType<CancelOperation>( ) );
    }

    [Fact]
    public void ADelayedAcquisitionBoundaryCannotMakeACanceledImageDeliveryInteractiveAgain( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlAltI );

        var dialog = Assert.Single( s.Effects.OfType<InsertImageFile>( ) );
        s
            .Key( TestKeys.Escape )
            .Send( new AcquisitionFinished( 0, dialog.Operation ) );

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Adding image…" } );
        s.Complete( dialog, OperationCompletion<ShapeClipboardResult>.Noted( "Canceled" ) );
        Assert.DoesNotContain( "shape-clipboard", s.Surfaces );
    }

    [Fact]
    public void ImageDialogProgressUsesAFriendlyVisibleCardAndItsCancelButtonCancelsTheOperation( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlAltI );

        var frame = s.App.Build( );
        Assert.Contains( frame, node => node.Payload is WidgetVisual { Kind: WidgetKind.Panel } );
        Assert.Contains( frame, node => node.Payload is WidgetVisual { Label: "Choose an image…" } );
        var cancel = Assert.Single( frame.Where( node => node.Payload is WidgetVisual { Kind: WidgetKind.Button, Label: "Cancel" } ) );
        s
            .Press( cancel.Bounds.Center.X, cancel.Bounds.Center.Y )
            .Release( );

        Assert.Single( s.Effects.OfType<CancelOperation>( ) );
    }

    [Fact]
    public void AnImageSelectionDoesNotOfferColourControlsThatCannotRecolourItsPixels( )
    {
        var s = Scenario
            .Start( session: ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.OpenSelectionProperties );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Crop image" } );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Color: not null } );
    }

    internal static Session ImageSession( )
    {
        var session = Session.Create( );
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 400, 200, 100 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Placement = new( new( 300, 250 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Image ),
            Size = new( 200, 100 )
        };

        return session with
        {
            Document = session.Document with
            {
                Assets = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( asset.Id, asset ),
                Scenes = [session.Document.Scenes[0] with { Shapes = [image] }]
            }
        };
    }
}
