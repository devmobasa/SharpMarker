using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed class RegionReviewPreparationTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MissingDrawingAssetsDoNotPreventReviewingTheValidRawCrop( bool includeDrawings )
    {
        var desktop = FakeDesktopCapture.Solid( 10, 10, 255, 0, 0 );
        var frozen = new AssetId( new string( 'b', 64 ) );
        var missing = new AssetId( new string( 'c', 64 ) );
        var png = CapturePixels.Png( desktop )!;
        var session = Session.Create( );
        session = session with
        {
            Document = session.Document with
            {
                Assets = session.Document.Assets.Add( missing, new( missing, "image/png", 5, 5, 100 ) ),
                Scenes =
                [
                    session.Document.Active with
                    {
                        Shapes =
                        [
                            new ImageShape
                            {
                                Id = ShapeId.New( ),
                                Asset = missing,
                                Placement = new( default, 0 ),
                                Size = new( 5, 5 ),
                                Style = session.Tools.StyleFor( Tool.Image )
                            }
                        ]
                    }
                ]
            }
        };

        var image = RegionReviewPreparation.Prepare( desktop, session, new( new( 10, 10 ) ) { Frozen = new( frozen, true ) }, new( 1, 2, 8, 9 ),
            id => id == frozen ? ( ReadOnlyMemory<byte>? ) png : null, includeDrawings, TestContext.Current.CancellationToken );

        using var raw = SKBitmap.Decode( image.Png.ToArray( ) );
        Assert.Equal( (7, 7), (raw.Width, raw.Height) );
        Assert.Equal( SKColors.Blue, raw.GetPixel( 0, 0 ) );
        Assert.NotNull( image.Region );
        Assert.Null( image.Region.Drawings );
        Assert.False( image.Region.IncludeDrawings );
        Assert.Contains( "Image missing", image.Region.DrawingsFailure?.Format( UiText.English ), StringComparison.Ordinal );
    }

    [Fact]
    public void BoardRegionUsesThePannedZoomedCanvasAndMapsItsNativeCropBackToSceneCoordinates( )
    {
        var desktop = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var frozen = new AssetId( new string( 'b', 64 ) );
        var png = CapturePixels.Png( desktop )!;
        var session = Session.Create( start: BoardId.Whiteboard );
        var rectangle = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 20 ), 0 ),
            Size = new( 10, 10 ),
            Style = session.Tools.StyleFor( Tool.Rectangle ) with { Stroke = new( 255, 0, 0 ), Fill = new( 255, 0, 0 ) }
        };

        session = session with
        {
            Document = session.Document with
            {
                Scenes =
                [
                    .. session.Document.Scenes.Select( scene => scene.Id == session.Document.ActiveScene ? scene with { Shapes = [rectangle] } : scene )
                ]
            }
        };

        var viewport = new Viewport( new( 100, 80 ) )
        {
            Zoom = 2,
            Pan = new( -20, -10 ),
            Offset = new( 5, 7 ),
            Frozen = new( frozen, true )
        };

        var image = RegionReviewPreparation.Prepare( desktop, session, viewport, new( 10, 10, 50, 50 ), _ => png, true,
            TestContext.Current.CancellationToken );

        Assert.Equal( new Rect2( 20, 17, 40, 37 ), image.Region!.Bounds );
        using var raw = SKBitmap.Decode( image.Png.ToArray( ) );
        using var drawn = SKBitmap.Decode( Assert
            .IsType<ReviewImage>( image.Region.Drawings )
            .Png.ToArray( ) );

        Assert.Equal( SKColors.Blue, raw.GetPixel( 20, 32 ) );
        Assert.Equal( SKColors.Red, drawn.GetPixel( 20, 32 ) );
        Assert.NotEqual( SKColors.Blue, drawn.GetPixel( 70, 70 ) );
    }

    [Theory]
    [InlineData( 1f )]
    [InlineData( 1.5f )]
    [InlineData( 2f )]
    public void RawAndAnnotatedCropsShareNativePixelsAndWorldPlacementEvenThroughZoom( float scale )
    {
        var desktop = FakeDesktopCapture.Solid( ( int ) (100 * scale), ( int ) (80 * scale), 255, 0, 0 );
        var frozen = new AssetId( new string( 'b', 64 ) );
        var png = CapturePixels.Png( desktop )!;
        var viewport = new Viewport( new( 100, 80 ) ) { Zoom = 2, Pan = new( -30, -20 ), Frozen = new( frozen, true ) };
        var session = Session.Create( );
        var rectangle = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 20 ), 0 ),
            Size = new( 20, 20 ),
            Style = session.Tools.StyleFor( Tool.Rectangle ) with { Stroke = new( 255, 0, 0, 255 ), Fill = new( 255, 0, 0, 255 ) }
        };

        session = session with
        {
            Document = session.Document with
            {
                Scenes =
                [
                    .. session.Document.Scenes.Select( scene => scene.Id == session.Document.ActiveScene ? scene with { Shapes = [rectangle] } : scene )
                ]
            }
        };

        var image = RegionReviewPreparation.Prepare( desktop, session, viewport, new( 10, 10, 50, 50 ), id => id == frozen ? png : null, true,
            TestContext.Current.CancellationToken );

        Assert.Equal( (( int ) (40 * scale), ( int ) (40 * scale)), (image.Width, image.Height) );
        Assert.Equal( new Rect2( 10, 10, 50, 50 ), image.Region!.Bounds );
        Assert.True( image.Region.IncludeDrawings );
        using var raw = SKBitmap.Decode( image.Png.ToArray( ) );
        using var drawn = SKBitmap.Decode( Assert
            .IsType<ReviewImage>( image.Region.Drawings )
            .Png.ToArray( ) );

        Assert.Equal( SKColors.Blue, raw.GetPixel( ( int ) (20 * scale), ( int ) (20 * scale) ) );
        Assert.Equal( SKColors.Red, drawn.GetPixel( ( int ) (20 * scale), ( int ) (20 * scale) ) );
        Assert.Equal( SKColors.Blue, drawn.GetPixel( 0, 0 ) );
        Assert.Equal( (raw.Width, raw.Height), (drawn.Width, drawn.Height) );
    }

    [Fact]
    public void FractionalEdgesRoundOutwardAndBoardBoundsDescribeThoseExactPixels( )
    {
        var desktop = FakeDesktopCapture.Solid( 150, 120, 0, 255, 0 );
        var frozen = new AssetId( new string( 'b', 64 ) );
        var png = CapturePixels.Png( desktop )!;
        var viewport = new Viewport( new( 100, 80 ) ) { Frozen = new( frozen, true ) };
        var image = RegionReviewPreparation.Prepare( desktop, Session.Create( ), viewport, new( 10.2f, 10.2f, 49.8f, 49.8f ), _ => png, false,
            TestContext.Current.CancellationToken );

        Assert.Equal( (60, 60), (image.Width, image.Height) );
        Assert.Equal( new Rect2( 10, 10, 50, 50 ), image.Region!.Bounds );
        using var actual = SKBitmap.Decode( ExportPixels.Crop( image.Png, new( 1, 2, 59, 58 ) ) );
        Assert.Equal( (58, 56), (actual.Width, actual.Height) );
        Assert.Equal( SKColors.Lime, actual.GetPixel( 0, 0 ) );
    }

    [Fact]
    public void CancellationAndRegionsOutsideTheDesktopFailBeforeReview( )
    {
        var desktop = FakeDesktopCapture.Solid( 10, 10, 0, 0, 0 );
        var frozen = new AssetId( new string( 'b', 64 ) );
        var png = CapturePixels.Png( desktop )!;
        var viewport = new Viewport( new( 10, 10 ) ) { Frozen = new( frozen, true ) };
        Assert.Throws<OperationCanceledException>( ( ) => RegionReviewPreparation.Prepare( desktop, Session.Create( ), new( new( 10, 10 ) ), new( 0, 0, 5, 5 ),
            _ => null, false, new CancellationToken( true ) ) );

        var outside = Assert.Throws<ArgumentException>( ( ) => RegionReviewPreparation.Prepare( desktop, Session.Create( ), viewport,
            new( 20, 20, 30, 30 ), _ => png, false, TestContext.Current.CancellationToken ) );

        Assert.Equal( "The region must lie inside the frozen desktop", outside.Message );
    }

    [Theory]
    [InlineData( false, true )]
    [InlineData( true, false )]
    public void MissingOrUnverifiedFrozenPixelsCannotBecomeAReview( bool verified, bool available )
    {
        var desktop = FakeDesktopCapture.Solid( 10, 10, 0, 0, 0 );
        var frozen = new AssetId( new string( 'b', 64 ) );
        var png = CapturePixels.Png( desktop )!;
        var viewport = new Viewport( new( 10, 10 ) ) { Frozen = new( frozen, verified ) };
        var error = Assert.Throws<ArgumentException>( ( ) => RegionReviewPreparation.Prepare( desktop, Session.Create( ), viewport, new( 0, 0, 5, 5 ),
            _ => available ? png : null, false, TestContext.Current.CancellationToken ) );

        Assert.Equal( "Region review needs the verified frozen desktop", error.Message );
    }

    /// <summary>
    /// On a monitor away from the canvas anchor the picker's region is that monitor's own desktop: the crop comes from its frozen pixels,
    /// the drawings on its part of the canvas land on them, and the reviewed region goes back to where it stands on the canvas.
    /// </summary>
    [Fact]
    public void ARegionOnAnotherMonitorCropsItsOwnDesktopAndStandsOnItsPartOfTheCanvas( )
    {
        var desktop = FakeDesktopCapture.Solid( 100, 80, 255, 0, 0 );
        var frozen = new AssetId( new string( 'b', 64 ) );
        var png = CapturePixels.Png( desktop )!;
        var viewport = new Viewport( new( 100, 80 ) )
        {
            Zoom = 2,
            Pan = new( -30, -20 ),
            SurfaceOffset = new( 1000, 0 ),
            Frozen = new( frozen, true )
        };

        var session = Session.Create( );
        var rectangle = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 1020, 20 ), 0 ),
            Size = new( 20, 20 ),
            Style = session.Tools.StyleFor( Tool.Rectangle ) with { Stroke = new( 255, 0, 0, 255 ), Fill = new( 255, 0, 0, 255 ) }
        };

        session = session with
        {
            Document = session.Document with
            {
                Scenes =
                [
                    .. session.Document.Scenes.Select( scene => scene.Id == session.Document.ActiveScene ? scene with { Shapes = [rectangle] } : scene )
                ]
            }
        };

        var image = RegionReviewPreparation.Prepare( desktop, session, viewport, new( 10, 10, 50, 50 ), id => id == frozen ? png : null, true,
            TestContext.Current.CancellationToken );

        Assert.Equal( new Rect2( 1010, 10, 1050, 50 ), image.Region!.Bounds );
        using var drawn = SKBitmap.Decode( Assert
            .IsType<ReviewImage>( image.Region.Drawings )
            .Png.ToArray( ) );

        Assert.Equal( SKColors.Red, drawn.GetPixel( 20, 20 ) );
        Assert.Equal( SKColors.Blue, drawn.GetPixel( 0, 0 ) );
        Assert.Equal( SKColors.Blue, drawn.GetPixel( 35, 35 ) );
    }
}
