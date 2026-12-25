using Avalonia.Headless.XUnit;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class CanvasReviewTests
{
    private const int NoiseWidth = 160;

    private const int NoiseHeight = 120;

    private const int NoiseSeed = 7;

    [AvaloniaFact]
    public async Task ReviewPreparationAndCropDeliveryUseTheSharedPixels( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        using var session = new PreviewSession( new PreviewSessionServices { ImageClipboard = clipboard } );
        session.Resize( new( 400, 300 ), 2 );
        var preferences = PreviewPreferences.Defaults;
        session.ApplyPreferences( preferences with { Authored = preferences.Authored with { Capture = files.Config } } );
        var policy = session.Controller.State.Operations;
        var preparation = policy.Admit( OperationSlot.Review, UiText.English.Operations );
        await session.RunCanvasEffect( new StartReviewPreparation( preparation.Id, session.Snapshot, false ) );
        Assert.False( policy.IsBusy( OperationSlot.Review ) );
        Assert.Contains( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "review" );

        var source = ExportPixels.Prepare( TestImages.Png( ), new FixedWorkerNotice( WorkerNoticeId.ReviewCanvasNative ) );
        var delivery = policy.Admit( OperationSlot.ReviewDelivery, UiText.English.Operations );
        await session.RunCanvasEffect( new DeliverReview( delivery.Id, source.Png, new( 2, 1, 6, 5 ), true ) );
        Assert.False( policy.IsBusy( OperationSlot.ReviewDelivery ) );
        Assert.NotNull( clipboard.Bytes );
        using var cropped = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( 4, cropped.Width );
        Assert.Equal( 4, cropped.Height );
        Assert.Equal( SKColors.Red, cropped.GetPixel( 0, 0 ) );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaTheory]
    [InlineData( false, false, false )]
    [InlineData( false, false, true )]
    [InlineData( true, false, false )]
    [InlineData( true, true, false )]
    public async Task ExportEffectUsesInjectedGeometryAndLeavesEditableSaveStateAlone( bool copy, bool alsoSave, bool configuredCopy )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        using var session = new PreviewSession( new PreviewSessionServices { ImageClipboard = clipboard } );
        var preferences = PreviewPreferences.Defaults;
        var capture = files.Config with { CopyToClipboard = configuredCopy };
        session.ApplyPreferences( preferences with { Authored = preferences.Authored with { Capture = capture } } );
        session.ExportGeometryRequested = ( ) => (session.Controller.State.Viewport with { Size = new( 200, 100 ) }, 2);
        session.AddTestScene( );
        var snapshot = session.Snapshot;
        var admission = session.Controller.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
        await session.RunCanvasEffect( new ExportCanvas( admission.Id, snapshot, snapshot.Document.ActiveScene, false, copy, alsoSave ) );
        Assert.Equal( copy || configuredCopy, clipboard.Bytes is not null );
        var paths = Directory.GetFiles( files.Path );
        Assert.Equal( !copy || alsoSave ? 1 : 0, paths.Length );
        var png = clipboard.Bytes ?? File.ReadAllBytes( Assert.Single( paths ) );
        using var bitmap = SKBitmap.Decode( png );
        Assert.Equal( 400, bitmap.Width );
        Assert.Equal( 200, bitmap.Height );
        Assert.Same( snapshot, session.Snapshot );
        Assert.True( session.HasChanges );
    }

    [AvaloniaFact]
    public async Task ReplacementDuringGeometryRefreshCannotStartTheReplacementsMatchingOperation( )
    {
        var clipboard = new ExportTestClipboard( );
        using var session = new PreviewSession( new PreviewSessionServices { ImageClipboard = clipboard } );
        var admission = session.Controller.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
        session.ExportGeometryRequested = ( ) =>
        {
            session.Restore( session.Snapshot );
            var next = session.Controller.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
            Assert.Equal( admission.Id, next.Id );

            return (session.Controller.State.Viewport, 1);
        };

        await session.RunCanvasEffect( new ExportCanvas( admission.Id, session.Snapshot, session.Snapshot.Document.ActiveScene, false, true ) );
        Assert.True( session.Controller.State.Operations.IsBusy( OperationSlot.Export ) );
        Assert.Null( clipboard.Bytes );
    }

    [AvaloniaFact]
    public async Task GeometryFailureAndMalformedReviewRetireOperationsWithoutPublication( )
    {
        var clipboard = new ExportTestClipboard( );
        using var session = new PreviewSession( new PreviewSessionServices { ImageClipboard = clipboard } );
        session.ExportGeometryRequested = ( ) => throw new InvalidOperationException( "No selected display" );
        var policy = session.Controller.State.Operations;
        var export = policy.Admit( OperationSlot.Export, UiText.English.Operations );
        await session.RunCanvasEffect( new ExportCanvas( export.Id, session.Snapshot, session.Snapshot.Document.ActiveScene, false, true ) );
        Assert.False( policy.IsBusy( OperationSlot.Export ) );
        var delivery = policy.Admit( OperationSlot.ReviewDelivery, UiText.English.Operations );
        await session.RunCanvasEffect( new DeliverReview( delivery.Id, new byte[] { 1, 2 }, new( 0, 0, 2, 2 ), true ) );
        Assert.False( policy.IsBusy( OperationSlot.ReviewDelivery ) );
        Assert.Null( clipboard.Bytes );
    }

    /// <summary>
    /// Every delivery from the review card decodes the PNG it crops, so a review whose PNG lost its last IDAT chunk, every other CRC and its
    /// end intact, reaches no file and no clipboard, whichever the delivery.
    /// </summary>
    [AvaloniaTheory]
    [InlineData( false, null )]
    [InlineData( true, null )]
    [InlineData( true, "both" )]
    public async Task AReviewPngMissingItsLastImageDataIsPublishedNowhere( bool clipboard, string? sink )
    {
        var png = DamagedPng.Of( NoisePng( ), PngDamage.FinalImageDataRemoved );

        var (copied, saved) = await DeliverReviewAsync( png, clipboard, sink );

        Assert.Null( copied );
        Assert.Empty( saved );
    }

    /// <summary>The control: the same delivery of the intact PNG saves it.</summary>
    [AvaloniaFact]
    public async Task TheIntactReviewPngIsSaved( )
    {
        var (_, saved) = await DeliverReviewAsync( NoisePng( ), false, null );

        Assert.Single( saved );
    }

    /// <summary>What a delivery from the review card publishes: the bytes copied, and the files saved.</summary>
    private static async Task<(byte[]? Copied, string[] Saved)> DeliverReviewAsync( byte[] png, bool clipboard, string? sink )
    {
        using var files = new ExportTestDirectory( );
        var images = new ExportTestClipboard( );
        using var session = new PreviewSession( new PreviewSessionServices { ImageClipboard = images } );
        var preferences = PreviewPreferences.Defaults;
        session.ApplyPreferences( preferences with { Authored = preferences.Authored with { Capture = files.Config } } );
        var policy = session.Controller.State.Operations;
        var delivery = policy.Admit( OperationSlot.ReviewDelivery, UiText.English.Operations );

        await session.RunCanvasEffect( new DeliverReview( delivery.Id, png, new( 0, 0, NoiseWidth, NoiseHeight ), clipboard ) { Sink = sink } );

        Assert.False( policy.IsBusy( OperationSlot.ReviewDelivery ) );

        return (images.Bytes, Directory.GetFiles( files.Path ));
    }

    /// <summary>An opaque PNG Skia encodes from noise, which spreads over several IDAT chunks as a busy page's review does.</summary>
    private static byte[] NoisePng( )
    {
        using var bitmap = new SKBitmap( NoiseWidth, NoiseHeight, SKColorType.Bgra8888, SKAlphaType.Premul );
        var pixels = bitmap.GetPixelSpan( );
        new Random( NoiseSeed ).NextBytes( pixels );
        for ( var alpha = 3; alpha < pixels.Length; alpha += 4 )
        {
            pixels[alpha] = byte.MaxValue;
        }

        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );

        return encoded.ToArray( );
    }
}
