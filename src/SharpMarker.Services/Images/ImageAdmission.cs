using System.Buffers.Binary;
using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Rendering;
using SharpMarker.Services.Wire;
using SkiaSharp;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Services.Images;

public sealed record ImageAdmission( AssetInfo? Asset, byte[]? Png, WorkerNotice? Failure );

/// <summary>Worker-owned admission and color conversion; only managed immutable bytes cross the owner boundary.</summary>
public static class ImageImporter
{
    /// <summary>Admits an encoded image, taking <paramref name="png"/> as its own: the caller must not write to it afterwards.</summary>
    public static ImageAdmission Admit( byte[] png, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( png
            .AsSpan( )
            .StartsWith( new byte[] { 0xff, 0xd8 } ) )
        {
            return Jpeg( png, stop );
        }

        if ( ContainerFailure( png, stop ) is { } containerFailure )
        {
            return new( null, null, RefusalMessage( containerFailure ) );
        }

        var result = ScenePngDecoder.Decode( png );
        if ( result is ScenePngDecode.Refused refused )
        {
            return new( null, null, RefusalMessage( refused.Reason ) );
        }

        using var image = (( ScenePngDecode.Decoded ) result).Image;
        stop.ThrowIfCancellationRequested( );

        return Accepted( png, DomainTokens.ProtocolNames.ImagePng, image.Width, image.Height );
    }

    private static ImageAdmission Jpeg( byte[] bytes, CancellationToken stop )
    {
        if ( bytes.Length > SceneImageLimits.MaximumEncodedBytes )
        {
            return new( null, null, WorkerNoticeId.JpegTooManyBytes );
        }

        using var data = SKData.CreateCopy( bytes );
        using var codec = SKCodec.Create( data );
        if ( codec is null || codec.EncodedFormat != SKEncodedImageFormat.Jpeg )
        {
            return new( null, null, WorkerNoticeId.JpegDamaged );
        }

        if ( codec.Info.Width > SceneImageLimits.MaximumAxis ||
             codec.Info.Height > SceneImageLimits.MaximumAxis ||
             ( long ) codec.Info.Width * codec.Info.Height > SceneImageLimits.MaximumPixels )
        {
            return new( null, null, RefusalMessage( PngRefusal.TooLarge ) );
        }

        var pixels = RasterDecoder.Decode( bytes, stop );

        return pixels is { } upright
            ? Accepted( bytes, DomainTokens.ProtocolNames.ImageJpeg, upright.Width, upright.Height )
            : new( null, null, WorkerNoticeId.JpegDamaged );
    }

    /// <summary>The admitted image, hashed once; it keeps the caller's array, which nothing writes to after admission.</summary>
    private static ImageAdmission Accepted( byte[] encoded, string mediaType, int width, int height )
    {
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( encoded ) ) );
        AdmittedImages.Record( encoded, id );

        return new( new( id, mediaType, width, height, encoded.Length ), encoded, null );
    }

    private static PngRefusal? ContainerFailure( ReadOnlySpan<byte> png, CancellationToken stop )
    {
        if ( png.Length > SceneImageLimits.MaximumEncodedBytes )
        {
            return PngRefusal.TooManyBytes;
        }

        if ( png.Length < 33 )
        {
            return PngRefusal.Truncated;
        }

        var offset = 8;
        while ( png.Length - offset >= 12 )
        {
            stop.ThrowIfCancellationRequested( );
            var length = BinaryPrimitives.ReadUInt32BigEndian( png[offset..] );
            if ( length > png.Length - offset - 12 )
            {
                return PngRefusal.Truncated;
            }

            var type = png.Slice( offset + 4, 4 );
            var data = png.Slice( offset + 8, ( int ) length );
            if ( PngCrc.Compute( png.Slice( offset + 4, 4 + ( int ) length ) ) != BinaryPrimitives.ReadUInt32BigEndian( png[(offset + 8 + ( int ) length)..] ) )
            {
                return PngRefusal.CorruptChunk;
            }

            if ( type.SequenceEqual( "acTL"u8 ) || type.SequenceEqual( "fcTL"u8 ) || type.SequenceEqual( "fdAT"u8 ) )
            {
                return PngRefusal.Animated;
            }

            if ( type.SequenceEqual( "eXIf"u8 ) && PngAdmission.InspectOrientation( data ) is { } orientation )
            {
                return orientation.Reason;
            }

            if ( type.SequenceEqual( "IEND"u8 ) )
            {
                return length == 0 && offset + 12 == png.Length ? null : PngRefusal.CorruptChunk;
            }

            if ( type.SequenceEqual( "IHDR"u8 ) && offset != 8 )
            {
                return PngRefusal.Truncated;
            }

            offset += 12 + ( int ) length;
        }

        return PngRefusal.Truncated;
    }

    private static WorkerNotice RefusalMessage( PngRefusal reason ) => new FixedWorkerNotice( RefusalKind( reason ) );

    private static WorkerNoticeId RefusalKind( PngRefusal reason ) => reason switch
    {
        PngRefusal.Animated => WorkerNoticeId.PngAnimated,
        PngRefusal.Truncated or PngRefusal.NoImageData or PngRefusal.Empty => WorkerNoticeId.PngIncomplete,
        PngRefusal.TooManyBytes => WorkerNoticeId.PngTooManyBytes,
        PngRefusal.TooLarge => WorkerNoticeId.ImageTooLarge,
        PngRefusal.NotPng => WorkerNoticeId.ImageNotPng,
        PngRefusal.UnsupportedOrientation => WorkerNoticeId.ImageNotUpright,
        PngRefusal.UnsupportedCriticalChunk => WorkerNoticeId.PngUnsupported,
        _ => WorkerNoticeId.PngDamaged
    };
}
