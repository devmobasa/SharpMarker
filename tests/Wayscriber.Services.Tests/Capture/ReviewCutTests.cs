using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

public sealed class ReviewCutTests
{
    [Fact]
    public void CutsRetainTheReviewCaptionIdentityAcrossALanguageChange( )
    {
        var png = Pixels( 40 );
        var source = new ReviewImage( png, png, 80, 60, WorkerNoticeId.ReviewRegion );
        var request = new PrepareReviewCuts( default, source, new( 0, 0, 80, 60 ), [new( ReviewCutAxis.Rows, 10, 20 )] );
        var result = ReviewCutPreparation.Prepare( request, TestContext.Current.CancellationToken );
        Assert.Equal( PseudoLocale.Expand( source.Caption.Format( UiText.English ) ), result.Caption.Format( PseudoLocale.Text ) );
        Assert.StartsWith( "[!!", result.Caption.Format( PseudoLocale.Text ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( TestKeys.CtrlC, false )]
    [InlineData( TestKeys.CtrlC, true )]
    [InlineData( TestKeys.CtrlS, false )]
    [InlineData( TestKeys.CtrlS, true )]
    [InlineData( TestKeys.Enter, false )]
    [InlineData( TestKeys.Enter, true )]
    [InlineData( TestKeys.B, false )]
    [InlineData( TestKeys.B, true )]
    public void EveryDestinationGetsExactCollapsedPixelsWithOrWithoutDrawings( string key, bool drawings )
    {
        var s = OpenReview( );
        var board = s.App.State.Session;
        s
            .Key( TestKeys.CtrlAltDown )
            .Key( TestKeys.X );

        Cut( s, 10, 10, 10, 20 );
        ComposeLatest( s );
        Cut( s, 20, 5, 30, 5 );
        ComposeLatest( s );
        if ( drawings )
        {
            s.Key( TestKeys.D );
            ComposeLatest( s );
        }

        var preview = Visual( s );
        Assert.Equal( (70f, 49f), (preview.ImageBounds.Width, preview.ImageBounds.Height) );
        Assert.True( preview.CropLocked );
        s.Key( key );
        ReadOnlyMemory<byte> png;
        PixelCrop crop;
        if ( key == TestKeys.B )
        {
            var insert = Assert.Single( s.Effects.OfType<InsertReviewedRegion>( ) );
            Assert.Equal( new Rect2( 100, 125, 450, 370 ), insert.Bounds );
            Assert.Equal( s.Scene.Id, insert.Scene );
            png = insert.Png;
            crop = insert.Crop;
        }
        else
        {
            var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
            Assert.Equal( key == TestKeys.CtrlC, delivery.Clipboard );
            Assert.Equal( key == TestKeys.Enter ? "both" : null, delivery.Sink );
            png = delivery.Png;
            crop = delivery.Crop;
        }

        Assert.Same( board, s.App.State.Session );
        Assert.Equal( new PixelCrop( 0, 0, 70, 49 ), crop );
        using var pixels = SKBitmap.Decode( ExportPixels.Crop( png, crop ) );
        var blue = drawings ? ( byte ) 180 : ( byte ) 40;
        Assert.Equal( (70, 49), (pixels.Width, pixels.Height) );
        Assert.Equal( new SKColor( 0, 1, blue ), pixels.GetPixel( 0, 0 ) );
        Assert.Equal( new SKColor( 35, 26, blue ), pixels.GetPixel( 25, 15 ) );
        Assert.Equal( new SKColor( 79, 59, blue ), pixels.GetPixel( 69, 48 ) );
    }

    [Fact]
    public void UndoRedoAndResetRestoreTheCorrespondingPixelVersions( )
    {
        var s = OpenReview( )
            .Key( TestKeys.X );

        Cut( s, 10, 10, 10, 20 );
        ComposeLatest( s );
        s.Key( TestKeys.CtrlZ );
        Assert.Equal( 60, Visual( s ).CropBounds.Height );
        s.Key( TestKeys.CtrlShiftZ );
        ComposeLatest( s );
        using var cut = SKBitmap.Decode( Visual( s ).Preview.ToArray( ) );
        Assert.Equal( (80, 50), (cut.Width, cut.Height) );
        Assert.Equal( new SKColor( 30, 25, 40 ), cut.GetPixel( 30, 15 ) );
        s.Key( TestKeys.R );
        using var restored = SKBitmap.Decode( Visual( s ).Preview.ToArray( ) );
        Assert.Equal( (80, 60), (restored.Width, restored.Height) );
        Assert.Equal( new SKColor( 30, 15, 40 ), restored.GetPixel( 30, 15 ) );
    }

    [Theory]
    [InlineData( ReviewCutAxis.Rows, 0, 60 )]
    [InlineData( ReviewCutAxis.Columns, 0, 80 )]
    [InlineData( ReviewCutAxis.Columns, -1, 20 )]
    [InlineData( ReviewCutAxis.Rows, 20, 20 )]
    public void InvalidBandsCannotPublishAnEmptyOrOutOfRangeImage( ReviewCutAxis axis, int start, int end )
    {
        var png = Pixels( 40 );
        var image = new ReviewImage( png, png, 80, 60, new DiagnosticWorkerNotice( "Region" ) );
        var request = new PrepareReviewCuts( default, image, new( 0, 0, 80, 60 ), [new( axis, start, end )] );
        Assert.Throws<ArgumentException>( ( ) => ReviewCutPreparation.Prepare( request, TestContext.Current.CancellationToken ) );
    }

    [Fact]
    public void CancellationStopsCompositionBeforeItPublishesPixels( )
    {
        var png = Pixels( 40 );
        var image = new ReviewImage( png, png, 80, 60, new DiagnosticWorkerNotice( "Region" ) );
        var request = new PrepareReviewCuts( default, image, new( 0, 0, 80, 60 ), [new( ReviewCutAxis.Rows, 10, 20 )] );
        Assert.Throws<OperationCanceledException>( ( ) => ReviewCutPreparation.Prepare( request, new( true ) ) );
    }

    [Fact]
    public void CutsOverASubsetCropCollapseExactSourcePixels( )
    {
        var png = Pixels( 40 );
        var source = new ReviewImage( png, png, 80, 60, WorkerNoticeId.ReviewRegion );
        var request = new PrepareReviewCuts( default, source, new( 10, 8, 70, 52 ),
            [new( ReviewCutAxis.Rows, 5, 15 ), new( ReviewCutAxis.Columns, 12, 22 )] );

        var result = ReviewCutPreparation.Prepare( request, TestContext.Current.CancellationToken );

        Assert.Equal( (50, 34), (result.Width, result.Height) );
        using var actual = SKBitmap.Decode( result.Png.ToArray( ) );
        using var preview = SKBitmap.Decode( result.Preview.ToArray( ) );

        Assert.Equal( (50, 34), (actual.Width, actual.Height) );
        Assert.Equal( (50, 34), (preview.Width, preview.Height) );
        Assert.Equal( new SKColor( 10, 8, 40 ), actual.GetPixel( 0, 0 ) );
        Assert.Equal( new SKColor( 32, 23, 40 ), actual.GetPixel( 12, 5 ) );
        Assert.Equal( new SKColor( 69, 51, 40 ), actual.GetPixel( 49, 33 ) );
    }

    private static Scenario OpenReview( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        s.Command( CommandNames.CaptureRegionInteractive );
        var frozen = new AssetId( new string( 'a', 64 ) );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( frozen, true ), Pixels( 40 ) ) );
        s
            .Press( 100, 120 )
            .Move( 500, 420 )
            .Release( );

        var raw = Pixels( 40 );
        var annotated = Pixels( 180 );
        var image = new ReviewImage( raw, raw, 80, 60, new DiagnosticWorkerNotice( "Region" ) )
        {
            Region = new( new( annotated, annotated, 80, 60, new DiagnosticWorkerNotice( "Drawings" ) ), s.Scene.Id, new( 100, 120, 500, 420 ), false )
        };

        return s.Complete( Assert.Single( s.Effects.OfType<PrepareRegionReview>( ) ), image );
    }

    private static byte[] Pixels( byte blue ) => ScenePngBuilder.Image( 80, 60, PngColor.Rgba, ( x, y ) => new( ( byte ) x, ( byte ) y, blue ) );

    private static ReviewVisual Visual( Scenario s ) => Assert.IsType<ReviewVisual>( s
        .App.Build( )
        .Single( node => node.Payload is ReviewVisual ).Payload );

    private static void Cut( Scenario s, int x, int y, int endX, int endY )
    {
        var bounds = Visual( s ).CropBounds;
        s
            .Press( bounds.Left + x, bounds.Top + y )
            .Move( bounds.Left + endX, bounds.Top + endY )
            .Release( );
    }

    private static void ComposeLatest( Scenario s )
    {
        var request = s
            .Effects.OfType<PrepareReviewCuts>( )
            .Last( );

        s.Complete( request, ReviewCutPreparation.Prepare( request, TestContext.Current.CancellationToken ) );
    }
}
