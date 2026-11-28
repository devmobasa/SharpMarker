using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// An export's PNG that is cut short, damaged, missing a chunk or followed by other bytes must not reach a sink. A direct export decodes it in
/// full before it is delivered, and the review card decodes it before every delivery: a save, a copy, both, a crop, a cut and a region placed
/// on the board. Either decode refuses each damage, the loss of a whole <c>IDAT</c> chunk whose neighbours are intact too.
/// </summary>
public sealed class DamagedExportPngTests
{
    private static readonly FixedWorkerNotice Caption = new( WorkerNoticeId.ReviewCanvasNative );

    public static TheoryData<PngDamage> EveryDamage => new( Enum.GetValues<PngDamage>( ) );

    [Theory]
    [MemberData( nameof( EveryDamage ) )]
    public void ADirectExportRefusesADamagedPng( PngDamage damage )
    {
        var export = ExportPreviewScenes.For( ExportPreviewCase.EveryAlphaLevelUnscaled );
        var png = DamagedPng.Of( export.Png( ), damage );

        Assert.Throws<ArgumentException>( ( ) => ExportPixels.Delivery( png, Caption ) );
    }

    /// <summary>Both hosts deliver from the review card, and place a reviewed region on the board, through this crop of the whole PNG.</summary>
    [Theory]
    [MemberData( nameof( EveryDamage ) )]
    public void AReviewDeliveryRefusesADamagedPng( PngDamage damage )
    {
        var export = ExportPreviewScenes.For( ExportPreviewCase.EveryAlphaLevelUnscaled );
        var png = DamagedPng.Of( export.Png( ), damage );

        Assert.Throws<ArgumentException>( ( ) => ExportPixels.Crop( png, new( 0, 0, export.Width, export.Height ) ) );
        Assert.Throws<ArgumentException>( ( ) => ExportPixels.Crop( png, new( 1, 1, 3, 3 ) ) );
    }

    /// <summary>A cut crops the review's PNG first, and the cut image is then delivered as any review is.</summary>
    [Theory]
    [MemberData( nameof( EveryDamage ) )]
    public void AReviewCutRefusesADamagedPng( PngDamage damage )
    {
        var export = ExportPreviewScenes.For( ExportPreviewCase.EveryAlphaLevelUnscaled );
        var png = DamagedPng.Of( export.Png( ), damage );
        var review = new ReviewImage( png, ReadOnlyMemory<byte>.Empty, export.Width, export.Height, Caption );
        var cuts = new PrepareReviewCuts( default, review, new( 0, 0, export.Width, export.Height ), [new( ReviewCutAxis.Rows, 10, 20 )] );

        Assert.Throws<ArgumentException>( ( ) => ReviewCutPreparation.Prepare( cuts, TestContext.Current.CancellationToken ) );
    }
}
