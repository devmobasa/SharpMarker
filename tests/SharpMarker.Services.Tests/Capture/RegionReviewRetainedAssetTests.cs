using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed class RegionReviewRetainedAssetTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ATruncatedRetainedDrawingAssetKeepsTheValidRawReview( bool includeDrawings )
    {
        var root = Directory.CreateTempSubdirectory( "sm-review-retained-" );
        try
        {
            var desktop = FakeDesktopCapture.Solid( 10, 10, 255, 0, 0 );
            var png = CapturePixels.Png( desktop )!;
            var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
            var frozen = new AssetId( new string( 'f', 64 ) );
            var path = Path.Combine( root.FullName, id.Sha256Hex );
            File.WriteAllBytes( path, png );
            var info = new AssetInfo( id, "image/png", 10, 10, png.Length );
            using var retained = RetainedAsset.Open( path, info );
            Assert.NotNull( retained );
            using ( var file = new FileStream( path, FileMode.Open, FileAccess.Write ) )
            {
                file.SetLength( 1 );
            }

            var session = Session.Create( );
            session = session with
            {
                Document = session.Document with
                {
                    Scenes = [session.Document.Active with { Background = new ImageBackground( id ) { Frame = new( 0, 0, 10, 10 ) } }],
                    Assets = session.Document.Assets.Add( id, info )
                }
            };

            ReadOnlyMemory<byte>? Read( AssetId asset )
            {
                if ( asset == frozen )
                {
                    return png;
                }

                using var bytes = new MemoryStream( );
                retained.CopyTo( bytes, TestContext.Current.CancellationToken );

                return bytes.ToArray( );
            }

            var review = RegionReviewPreparation.Prepare( desktop, session, new( new( 10, 10 ) ) { Frozen = new( frozen, true ) },
                new( 1, 2, 8, 9 ), Read, includeDrawings, TestContext.Current.CancellationToken );
            using var raw = SKBitmap.Decode( review.Png.ToArray( ) );
            Assert.Equal( (7, 7), (raw.Width, raw.Height) );
            Assert.Equal( SKColors.Blue, raw.GetPixel( 0, 0 ) );
            Assert.NotNull( review.Region );
            Assert.Null( review.Region.Drawings );
            Assert.False( review.Region.IncludeDrawings );
            Assert.Equal( "Drawings unavailable: Retained asset content changed.. Raw capture is still available",
                review.Region.DrawingsFailure!.Format( UiText.English ) );
            Assert.StartsWith( "[!!", review.Region.DrawingsFailure.Format( PseudoLocale.Text ), StringComparison.Ordinal );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
