using System.Buffers.Binary;
using System.Security.Cryptography;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Operations;
using Wayscriber.Rendering;
using Wayscriber.Services.Wire;
using DomainTokens = global::Wayscriber.Domain;

namespace Wayscriber.Services.Images;

public sealed record ImageAdmission( AssetInfo? Asset, byte[]? Png, WorkerNotice? Failure );

/// <summary>Worker-owned admission and color conversion; only managed immutable bytes cross the owner boundary.</summary>
public static class ImageImporter
{
    private const int ChunkOverhead = 12;

    private const int HeaderLength = 13;

    private const int MinimumPngBytes = 33;

    private static ReadOnlySpan<byte> PngSignature => [0x89, ( byte ) 'P', ( byte ) 'N', ( byte ) 'G', 0x0D, 0x0A, 0x1A, 0x0A];

    private static ReadOnlySpan<byte> ImageDataChunk => [( byte ) 'I', ( byte ) 'D', ( byte ) 'A', ( byte ) 'T'];

    private static ReadOnlySpan<byte> PaletteChunk => [( byte ) 'P', ( byte ) 'L', ( byte ) 'T', ( byte ) 'E'];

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

        if ( InspectPng( png, stop, out var size ) is { } containerFailure )
        {
            return new( null, null, RefusalMessage( containerFailure ) );
        }

        var result = ScenePngDecoder.DecodeAdmitted( png, size );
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
        AdmittedImages.Record( encoded, id, mediaType, width, height );

        return new( new( id, mediaType, width, height, encoded.Length ), encoded, null );
    }

    /// <summary>Validates PNG container structure, header dimensions, orientation and chunk CRCs in one pass.</summary>
    private static PngRefusal? InspectPng( ReadOnlySpan<byte> png, CancellationToken stop, out PixelSize size )
    {
        size = default;
        if ( png.Length > SceneImageLimits.MaximumEncodedBytes )
        {
            return PngRefusal.TooManyBytes;
        }

        if ( png.Length < MinimumPngBytes )
        {
            return PngRefusal.Truncated;
        }

        if ( !png.StartsWith( PngSignature ) )
        {
            return PngRefusal.NotPng;
        }

        PixelSize? headerSize = null;
        var seenIdat = false;
        var offset = PngSignature.Length;
        while ( png.Length - offset >= ChunkOverhead )
        {
            stop.ThrowIfCancellationRequested( );
            var length = BinaryPrimitives.ReadUInt32BigEndian( png[offset..] );
            var type = png.Slice( offset + 4, 4 );
            if ( length > int.MaxValue || !IsValidChunkType( type ) )
            {
                return PngRefusal.CorruptChunk;
            }

            if ( length > png.Length - offset - ChunkOverhead )
            {
                return PngRefusal.Truncated;
            }

            var data = png.Slice( offset + 8, ( int ) length );
            var storedCrc = BinaryPrimitives.ReadUInt32BigEndian( png[(offset + 8 + ( int ) length)..] );
            if ( PngCrc.Compute( png.Slice( offset + 4, 4 + ( int ) length ) ) != storedCrc )
            {
                return PngRefusal.CorruptChunk;
            }

            if ( headerSize is null )
            {
                if ( !type.SequenceEqual( "IHDR"u8 ) )
                {
                    return PngRefusal.InvalidHeader;
                }

                if ( ReadHeader( data, out var parsed ) is { } headerFailure )
                {
                    return headerFailure;
                }

                headerSize = parsed;
            }
            else if ( type.SequenceEqual( "IEND"u8 ) )
            {
                if ( !seenIdat )
                {
                    return PngRefusal.NoImageData;
                }

                if ( length != 0 || offset + ChunkOverhead != png.Length )
                {
                    return PngRefusal.CorruptChunk;
                }

                size = headerSize.Value;

                return null;
            }
            else if ( type.SequenceEqual( ImageDataChunk ) )
            {
                seenIdat = true;
            }
            else if ( InspectBodyChunk( type, data ) is { } chunkFailure )
            {
                return chunkFailure;
            }

            offset += ChunkOverhead + ( int ) length;
        }

        return PngRefusal.Truncated;
    }

    private static PngRefusal? InspectBodyChunk( ReadOnlySpan<byte> type, ReadOnlySpan<byte> data )
    {
        if ( type.SequenceEqual( "IHDR"u8 ) )
        {
            return PngRefusal.InvalidHeader;
        }

        if ( type.SequenceEqual( "acTL"u8 ) || type.SequenceEqual( "fcTL"u8 ) || type.SequenceEqual( "fdAT"u8 ) )
        {
            return PngRefusal.Animated;
        }

        if ( type.SequenceEqual( "eXIf"u8 ) && PngAdmission.InspectOrientation( data ) is { } orientation )
        {
            return orientation.Reason;
        }

        if ( !type.SequenceEqual( PaletteChunk ) && char.IsAsciiLetterUpper( ( char ) type[0] ) )
        {
            return PngRefusal.UnsupportedCriticalChunk;
        }

        return null;
    }

    private static PngRefusal? ReadHeader( ReadOnlySpan<byte> data, out PixelSize size )
    {
        size = default;
        if ( data.Length != HeaderLength )
        {
            return PngRefusal.InvalidHeader;
        }

        var width = BinaryPrimitives.ReadUInt32BigEndian( data );
        var height = BinaryPrimitives.ReadUInt32BigEndian( data[4..] );
        var bitDepth = data[8];
        var colorType = data[9];
        if ( width is 0 or > int.MaxValue ||
             height is 0 or > int.MaxValue ||
             !IsValidDepth( colorType, bitDepth ) ||
             data[10] != 0 ||
             data[11] != 0 ||
             data[12] > 1 )
        {
            return PngRefusal.InvalidHeader;
        }

        var pixels = checked(( long ) width * height);
        if ( width > SceneImageLimits.MaximumAxis || height > SceneImageLimits.MaximumAxis || pixels > SceneImageLimits.MaximumPixels )
        {
            return PngRefusal.TooLarge;
        }

        size = new PixelSize( ( int ) width, ( int ) height );

        return null;
    }

    private static bool IsValidDepth( byte colorType, byte bitDepth ) => colorType switch
    {
        0 => bitDepth is 1 or 2 or 4 or 8 or 16,
        3 => bitDepth is 1 or 2 or 4 or 8,
        2 or 4 or 6 => bitDepth is 8 or 16,
        _ => false
    };

    private static bool IsValidChunkType( ReadOnlySpan<byte> type )
    {
        foreach ( var value in type )
        {
            if ( !char.IsAsciiLetter( ( char ) value ) )
            {
                return false;
            }
        }

        return true;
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
