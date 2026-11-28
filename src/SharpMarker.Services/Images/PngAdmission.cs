using System.Buffers.Binary;
using System.Globalization;

namespace SharpMarker.Services.Images;

/// <summary>Per-image admission limits for a scene image, checked before any pixel is decoded.</summary>
public static class SceneImageLimits
{
    /// <summary>Largest accepted encoded PNG, 32 MiB.</summary>
    public const int MaximumEncodedBytes = 32 * 1024 * 1024;

    /// <summary>Largest accepted width or height.</summary>
    public const int MaximumAxis = 16_384;

    /// <summary>Largest accepted width × height, which bounds one decoded raster to 64,000,000 bytes.</summary>
    public const long MaximumPixels = 16_000_000;
}

/// <summary>Why encoded bytes are not accepted as a scene image.</summary>
internal enum PngRefusal
{
    /// <summary>No bytes.</summary>
    Empty,

    /// <summary>More than <see cref = "SceneImageLimits.MaximumEncodedBytes"/>.</summary>
    TooManyBytes,

    /// <summary>The PNG signature is missing.</summary>
    NotPng,

    /// <summary>The data ends inside a chunk or before any image data.</summary>
    Truncated,

    /// <summary>A chunk has an impossible length, an invalid type or a CRC mismatch.</summary>
    CorruptChunk,

    /// <summary>The header chunk is missing, repeated or describes an invalid image.</summary>
    InvalidHeader,

    /// <summary>A critical chunk this decoder does not know appears before the image data.</summary>
    UnsupportedCriticalChunk,

    /// <summary>An <c>acTL</c> chunk marks an animated PNG.</summary>
    Animated,

    /// <summary>An <c>eXIf</c> orientation other than 1 (upright), or one that cannot be read.</summary>
    UnsupportedOrientation,

    /// <summary>An axis exceeds <see cref = "SceneImageLimits.MaximumAxis"/> or the area exceeds <see cref = "SceneImageLimits.MaximumPixels"/>.</summary>
    TooLarge,

    /// <summary>The image ends without any image data.</summary>
    NoImageData,

    /// <summary>
    /// The codec could not decode all image data. The pinned codec reports truncated and corrupt
    /// data alike (as incomplete input), so the two are not distinguished.
    /// </summary>
    CorruptImageData,
}

/// <summary>The outcome of inspecting encoded bytes before decoding them.</summary>
internal abstract record PngInspection
{
    private PngInspection( )
    {
    }

    /// <summary>The metadata before the first <c>IDAT</c> chunk is acceptable; the size comes from <c>IHDR</c>.</summary>
    internal sealed record Accepted( PixelSize Size ) : PngInspection;

    /// <summary>The bytes are refused. <paramref name = "Detail"/> is diagnostic text for logs, not user interface.</summary>
    internal sealed record Refused( PngRefusal Reason, string Detail ) : PngInspection;
}

/// <summary>
/// Bounded structural check of a PNG before decoding. The pinned SkiaSharp codec reports neither
/// APNG animation nor <c>eXIf</c> orientation, so both are detected here.
/// </summary>
/// <remarks>
/// The walk checks the signature, then each chunk's length, type and CRC, and stops after the first
/// <c>IDAT</c> chunk (success), at <c>IEND</c> or at the first error. It never reads past the
/// buffer, so its work is bounded by <see cref = "SceneImageLimits.MaximumEncodedBytes"/>. Later image
/// data is left to the codec, which reports truncated or corrupt data. PNG (third edition)
/// requires <c>acTL</c> and <c>eXIf</c> before the first <c>IDAT</c>, so stopping there is
/// complete for both. Unknown ancillary chunks are ignored.
/// </remarks>
internal static class PngAdmission
{
    private const int ChunkOverhead = 12;

    private const int HeaderLength = 13;

    private const ushort OrientationTag = 0x0112;

    private const ushort ShortType = 3;

    private static ReadOnlySpan<byte> Signature => [0x89, ( byte ) 'P', ( byte ) 'N', ( byte ) 'G', 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Inspects <paramref name = "png"/> without decoding pixels.</summary>
    /// <returns><see cref = "PngInspection.Accepted"/> with the header size, or the first reason to refuse.</returns>
    public static PngInspection Inspect( ReadOnlySpan<byte> png )
    {
        if ( png.IsEmpty )
        {
            return Refuse( PngRefusal.Empty, "The data is empty." );
        }

        if ( png.Length > SceneImageLimits.MaximumEncodedBytes )
        {
            return Refuse( PngRefusal.TooManyBytes, $"The data is {png.Length} bytes." );
        }

        if ( !png.StartsWith( Signature ) )
        {
            return Refuse( PngRefusal.NotPng, "The PNG signature is missing." );
        }

        PixelSize? size = null;
        var offset = Signature.Length;
        while ( true )
        {
            if ( png.Length - offset < 8 )
            {
                return Refuse( PngRefusal.Truncated, $"The data ends at offset {offset} before a chunk header." );
            }

            var length = BinaryPrimitives.ReadUInt32BigEndian( png[offset..] );
            var type = png.Slice( offset + 4, 4 );
            var name = ChunkName( type );
            if ( length > int.MaxValue || !IsValidType( type ) )
            {
                return Refuse( PngRefusal.CorruptChunk, $"Chunk '{name}' at offset {offset} has length {length} or an invalid type." );
            }

            if ( png.Length - offset - ChunkOverhead < length )
            {
                return Refuse( PngRefusal.Truncated, $"Chunk '{name}' at offset {offset} needs {length} data bytes." );
            }

            var data = png.Slice( offset + 8, ( int ) length );
            var storedCrc = BinaryPrimitives.ReadUInt32BigEndian( png[(offset + 8 + ( int ) length)..] );
            if ( PngCrc.Compute( png.Slice( offset + 4, 4 + ( int ) length ) ) != storedCrc )
            {
                return Refuse( PngRefusal.CorruptChunk, $"Chunk '{name}' at offset {offset} has a CRC mismatch." );
            }

            if ( size is null )
            {
                if ( name != LocalNames.IHDR )
                {
                    return Refuse( PngRefusal.InvalidHeader, $"The first chunk is '{name}', not 'IHDR'." );
                }

                var header = ReadHeader( data );
                if ( header is PngInspection.Refused refused )
                {
                    return refused;
                }

                size = (( PngInspection.Accepted ) header).Size;
            }
            else
            {
                var refusal = InspectChunk( name, data, offset );
                if ( refusal is not null )
                {
                    return refusal;
                }

                if ( name == LocalNames.IDAT )
                {
                    return new PngInspection.Accepted( size.Value );
                }
            }

            offset += ChunkOverhead + ( int ) length;
        }
    }

    private static PngInspection.Refused? InspectChunk( string name, ReadOnlySpan<byte> data, int offset ) => name switch
    {
        LocalNames.IDAT or LocalNames.PLTE => null,
        LocalNames.IHDR => Refuse( PngRefusal.InvalidHeader, $"A second 'IHDR' appears at offset {offset}." ),
        LocalNames.IEND => Refuse( PngRefusal.NoImageData, "'IEND' appears before any 'IDAT'." ),
        LocalNames.AcTL => Refuse( PngRefusal.Animated, $"'acTL' at offset {offset} marks an animated PNG." ),
        LocalNames.EXIf => InspectOrientation( data ),
        _ when char.IsAsciiLetterUpper( name[0] ) => Refuse( PngRefusal.UnsupportedCriticalChunk,
            $"Critical chunk '{name}' at offset {offset} is not supported." ),
        _ => null,
    };

    private static PngInspection ReadHeader( ReadOnlySpan<byte> data )
    {
        if ( data.Length != HeaderLength )
        {
            return Refuse( PngRefusal.InvalidHeader, $"'IHDR' has {data.Length} data bytes, not {HeaderLength}." );
        }

        var width = BinaryPrimitives.ReadUInt32BigEndian( data );
        var height = BinaryPrimitives.ReadUInt32BigEndian( data[4..] );
        var (bitDepth, colorType) = (data[8], data[9]);
        if ( width is 0 or > int.MaxValue ||
             height is 0 or > int.MaxValue ||
             !IsValidDepth( colorType, bitDepth ) ||
             data[10] != 0 ||
             data[11] != 0 ||
             data[12] > 1 )
        {
            return Refuse( PngRefusal.InvalidHeader,
                $"'IHDR' describes {width}x{height}, depth {bitDepth}, color type {colorType}, methods {data[10]}/{data[11]}/{data[12]}." );
        }

        var pixels = checked(( long ) width * height);
        if ( width > SceneImageLimits.MaximumAxis || height > SceneImageLimits.MaximumAxis || pixels > SceneImageLimits.MaximumPixels )
        {
            return Refuse( PngRefusal.TooLarge, $"The image is {width}x{height} ({pixels.ToString( CultureInfo.InvariantCulture )} pixels)." );
        }

        return new PngInspection.Accepted( new PixelSize( ( int ) width, ( int ) height ) );
    }

    private static bool IsValidDepth( byte colorType, byte bitDepth ) => colorType switch
    {
        0 => bitDepth is 1 or 2 or 4 or 8 or 16,
        3 => bitDepth is 1 or 2 or 4 or 8,
        2 or 4 or 6 => bitDepth is 8 or 16,
        _ => false,
    };

    /// <summary>Reads IFD0's Orientation from a TIFF-structured <c>eXIf</c> payload. A missing tag means upright.</summary>
    internal static PngInspection.Refused? InspectOrientation( ReadOnlySpan<byte> exif )
    {
        if ( exif.Length < 8 || !(exif.StartsWith( "II*\0"u8 ) || exif.StartsWith( "MM\0*"u8 )) )
        {
            return Refuse( PngRefusal.UnsupportedOrientation, "'eXIf' does not start with a TIFF header." );
        }

        var bigEndian = exif[0] == ( byte ) 'M';

        ushort U16( ReadOnlySpan<byte> bytes ) => bigEndian ? BinaryPrimitives.ReadUInt16BigEndian( bytes ) : BinaryPrimitives.ReadUInt16LittleEndian( bytes );

        uint U32( ReadOnlySpan<byte> bytes ) => bigEndian ? BinaryPrimitives.ReadUInt32BigEndian( bytes ) : BinaryPrimitives.ReadUInt32LittleEndian( bytes );

        var directory = ( long ) U32( exif[4..] );
        if ( directory < 8 || directory > exif.Length - 2 )
        {
            return Refuse( PngRefusal.UnsupportedOrientation, $"'eXIf' IFD0 offset {directory} is outside its {exif.Length} bytes." );
        }

        var entries = U16( exif[( int ) directory..] );
        var first = ( int ) directory + 2;
        if ( first + (entries * 12L) > exif.Length )
        {
            return Refuse( PngRefusal.UnsupportedOrientation, $"'eXIf' IFD0 lists {entries} entries beyond its {exif.Length} bytes." );
        }

        for ( var index = 0; index < entries; index++ )
        {
            var entry = exif.Slice( first + (index * 12), 12 );
            if ( U16( entry ) != OrientationTag )
            {
                continue;
            }

            if ( U16( entry[2..] ) != ShortType || U32( entry[4..] ) != 1 )
            {
                return Refuse( PngRefusal.UnsupportedOrientation, "'eXIf' Orientation is not a single SHORT." );
            }

            var orientation = U16( entry[8..] );

            return orientation == 1 ? null : Refuse( PngRefusal.UnsupportedOrientation, $"'eXIf' Orientation is {orientation}." );
        }

        return null;
    }

    private static bool IsValidType( ReadOnlySpan<byte> type )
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

    private static string ChunkName( ReadOnlySpan<byte> type )
    {
        Span<char> text = stackalloc char[4];
        for ( var index = 0; index < 4; index++ )
        {
            text[index] = type[index] is >= 0x20 and < 0x7F ? ( char ) type[index] : '?';
        }

        return new string( text );
    }

    private static PngInspection.Refused Refuse( PngRefusal reason, string detail ) => new( reason, detail );
}

/// <summary>The CRC-32 used by PNG chunks (ISO 3309 / ITU-T V.42, polynomial 0xEDB88320).</summary>
internal static class PngCrc
{
    private static readonly uint[] Table = CreateTable( );

    /// <summary>Returns the CRC of <paramref name = "bytes"/> as stored after a chunk.</summary>
    public static uint Compute( ReadOnlySpan<byte> bytes )
    {
        var crc = 0xFFFFFFFFu;
        foreach ( var value in bytes )
        {
            crc = Table[( int ) ((crc ^ value) & 0xFF)] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] CreateTable( )
    {
        var table = new uint[256];
        for ( var index = 0u; index < 256; index++ )
        {
            var value = index;
            for ( var bit = 0; bit < 8; bit++ )
            {
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            }

            table[index] = value;
        }

        return table;
    }
}

internal readonly record struct PixelSize( int Width, int Height );

file static class LocalNames
{
    internal const string AcTL = "acTL";

    internal const string EXIf = "eXIf";

    internal const string IDAT = "IDAT";

    internal const string IEND = "IEND";

    internal const string IHDR = "IHDR";

    internal const string PLTE = "PLTE";
}
