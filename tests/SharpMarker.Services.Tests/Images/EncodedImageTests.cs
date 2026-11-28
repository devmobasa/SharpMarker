using System.Buffers.Binary;
using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed class EncodedImageTests
{
    [Fact]
    public void ImageAdmissionKeepsTheOriginalPngBytesAndTheirHash( )
    {
        var bytes = ScenePngBuilder.Fixture( "tagged-srgb.png" );
        var image = ImageImporter.Admit( bytes, TestContext.Current.CancellationToken );
        Assert.Null( image.Failure?.Format( UiText.English ) );
        Assert.Equal( bytes, image.Png );
        Assert.Equal( Convert.ToHexStringLower( SHA256.HashData( bytes ) ), image.Asset!.Id.Sha256Hex );
    }

    [Theory]
    [InlineData( 1, 40, 20, false, true )]
    [InlineData( 2, 40, 20, false, false )]
    [InlineData( 3, 40, 20, false, false )]
    [InlineData( 4, 40, 20, false, true )]
    [InlineData( 5, 20, 40, true, true )]
    [InlineData( 7, 20, 40, true, false )]
    [InlineData( 8, 20, 40, true, false )]
    [InlineData( 6, 20, 40, true, true )]
    public void JpegAdmissionAndRasterApplyExifWithoutChangingTheStoredBytes( int orientation, int width, int height, bool rotated, bool firstBlue )
    {
        var bytes = Jpeg( orientation );
        var image = ImageImporter.Admit( bytes, TestContext.Current.CancellationToken );
        Assert.Null( image.Failure?.Format( UiText.English ) );
        Assert.Equal( "image/jpeg", image.Asset!.MediaType );
        Assert.Equal( (width, height), (image.Asset.Width, image.Asset.Height) );
        Assert.Equal( bytes, image.Png );
        var decoded = RasterDecoder.Decode( bytes, TestContext.Current.CancellationToken );
        Assert.NotNull( decoded );
        Assert.Equal( (width, height), (decoded.Value.Width, decoded.Value.Height) );
        using var bitmap = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        decoded.Value.Bgra.Span.CopyTo( bitmap.GetPixelSpan( ) );
        var first = bitmap.GetPixel( 5, 5 );
        var last = bitmap.GetPixel( rotated ? 5 : 35, rotated ? 35 : 5 );
        var blue = firstBlue ? first : last;
        var red = firstBlue ? last : first;
        Assert.True( blue is { Blue: > 240, Red: < 15 } );
        Assert.True( red is { Red: > 240, Blue: < 15 } );
    }

    [Fact]
    public void RotatedJpegPixelsAgreeAcrossClipboardSessionAndExport( )
    {
        var bytes = Jpeg( 6 );
        var admitted = ImageImporter.Admit( bytes, TestContext.Current.CancellationToken );
        var asset = Assert.IsType<AssetInfo>( admitted.Asset );
        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = new( 20, 40 ),
            Placement = default,
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Image )
        };

        var encoded = ShapeClipboardCodec.Encode( new( Guid.NewGuid( ), 1, [shape], [new( asset, bytes )] ), TestContext.Current.CancellationToken );
        var clipboard = ShapeClipboardCodec.Decode( encoded, TestContext.Current.CancellationToken );
        Assert.Null( clipboard.Failure?.Format( UiText.English ) );
        Assert.Equal( bytes, Assert
            .Single( clipboard.Value!.Assets )
            .Bytes.ToArray( ) );

        var imported = ImageSceneEdits.Import( Session.Create( ), asset, "JPEG", SharpMarker.Domain.Kinds.KindCatalog.Create( ) );
        Assert.True( imported.Success );
        var scene = Scene.Create( "Upright", new BoardBackground( new( 255, 255, 255 ) ) ) with { Shapes = [shape] };
        var png = DocumentRaster.Render( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), new( new( 20, 40 ) ), 20, 40, _ => bytes,
            _ => asset, stop: TestContext.Current.CancellationToken );

        using var output = SKBitmap.Decode( png );
        Assert.True( output.GetPixel( 5, 5 )
                         .Blue >
                     240 );

        Assert.True( output.GetPixel( 5, 35 )
                         .Red >
                     240 );
    }

    [Fact]
    public void CroppedRotatedJpegAndUndoHistorySurviveSaveAsWithOriginalAssets( )
    {
        var folder = Directory.CreateTempSubdirectory( "sharp-images-" );
        try
        {
            var bytes = Jpeg( 6 );
            var asset = ImageImporter.Admit( bytes, TestContext.Current.CancellationToken ).Asset!;

            var session = Session.Create( );
            var image = new ImageShape
            {
                Id = ShapeId.New( ),
                Asset = asset.Id,
                Size = new( 20, 40 ),
                Placement = new( new( 100, 80 ), .7f ),
                Style = session.Tools.StyleFor( Tool.Image )
            };

            var scene = session.Document.Scenes[0] with { Shapes = [image] };
            session = session with { Document = session.Document with { Scenes = [scene], Assets = session.Document.Assets.Add( asset.Id, asset ) } };
            var cropped = SharpMarker.Domain.Kinds.ImageGeometry.Crop( image, new( 2, 4, 20, 40 ), asset );
            session = HistoryEdits.Commit( session, scene.Id, scene with { Shapes = [cropped] }, "Crop", SharpMarker.Domain.Kinds.KindCatalog.Create( ) ).Value;

            using var store = new SessionStore( Path.Combine( folder.FullName, "Original.wayscriber" ) );
            using var saved = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [asset.Id] = bytes } ).Value;

            Assert.NotNull( saved );
            var copied = new SessionOperations( ).SaveAs( store, saved, Path.Combine( folder.FullName, "Copy.wayscriber" ) );
            using var copy = copied.Active?.Value;
            Assert.True( copied.Success );
            Assert.Equal( cropped, copy!
                .Session.Document.Scenes[0]
                .Shapes[0] );

            var undone = HistoryEdits.Undo( copy.Session, scene.Id, SharpMarker.Domain.Kinds.KindCatalog.Create( ) );
            Assert.True( undone.Success );
            Assert.Equal( image, undone
                .Value.Document.Scenes[0]
                .Shapes[0] );

            using var retained = new MemoryStream( );
            copy
                .RetainedAssets[asset.Id]
                .CopyTo( retained, TestContext.Current.CancellationToken );

            Assert.Equal( bytes, retained.ToArray( ) );
            Assert.Equal( bytes, File.ReadAllBytes( Path.Combine( folder.FullName, "Copy.assets", asset.Id.Sha256Hex ) ) );
        }
        finally
        {
            folder.Delete( true );
        }
    }

    [Fact]
    public void ATruncatedJpegIsRefusedInsteadOfPublishingPartialPixels( )
    {
        var bytes = Jpeg( 6 );
        var image = ImageImporter.Admit( bytes[..(bytes.Length / 2)], TestContext.Current.CancellationToken );
        Assert.Null( image.Asset );
        Assert.StartsWith( "Image not added:", image.Failure?.Format( UiText.English ) );
    }

    private static byte[] Jpeg( int orientation )
    {
        using var bitmap = new SKBitmap( 40, 20 );
        using ( var canvas = new SKCanvas( bitmap ) )
        {
            canvas.Clear( SKColors.Blue );
            using var paint = new SKPaint { Color = SKColors.Red };
            canvas.DrawRect( 20, 0, 20, 20, paint );
        }

        using var encoded = bitmap.Encode( SKEncodedImageFormat.Jpeg, 100 );
        var bytes = encoded.ToArray( );
        byte[] exif =
        [
            .. "Exif\0\0"u8.ToArray( ), 0x49, 0x49, 42, 0, 8, 0, 0, 0, 1, 0,
            0x12, 1, 3, 0, 1, 0, 0, 0, ( byte ) orientation, 0, 0, 0, 0, 0, 0, 0
        ];

        var marker = new byte[4];
        marker[0] = 0xff;
        marker[1] = 0xe1;
        BinaryPrimitives.WriteUInt16BigEndian( marker.AsSpan( 2 ), ( ushort ) (exif.Length + 2) );

        return [.. bytes[..2], .. marker, .. exif, .. bytes[2..]];
    }
}
