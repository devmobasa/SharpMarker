using System.Buffers.Binary;
using global::Wayland;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// A capture holds the upright image as transformed by the output's transform: rotations turn it counter-clockwise, flipped forms mirror it
/// around the vertical axis first. Each case below spells out, by hand, the buffer a compositor stores for the upright image
/// <c>a b c / d e f</c>, so turning it upright is checked against the definition, not against its own inverse.
/// </summary>
public sealed class CapturePixelTests
{
    private static readonly Rgba[] Upright =
    [
        new( 200, 0, 0 ), new( 0, 200, 0 ), new( 0, 0, 200 ), new( 90, 60, 30 ), new( 10, 250, 120 ),
        new( 255, 255, 1 )
    ];

    [Theory]
    [InlineData( "Normal", "abc def" )]
    [InlineData( "Rotated90", "cf be ad" )]
    [InlineData( "Rotated180", "fed cba" )]
    [InlineData( "Rotated270", "da eb fc" )]
    [InlineData( "Flipped", "cba fed" )]
    [InlineData( "Flipped90", "ad be cf" )]
    [InlineData( "Flipped180", "def abc" )]
    [InlineData( "Flipped270", "fc eb da" )]
    public void EachTransformIsUndoneExactlyOnce( string transform, string buffer )
    {
        var rows = buffer.Split( ' ' );
        var layout = new CaptureLayout( rows[0].Length, rows.Length, rows[0].Length * 4 + 12, WlShm.FormatEnum.Xrgb8888,
            Enum.Parse<OutputTransform>( transform ), false );

        var pixels = Store( rows, layout );

        Assert.Equal( (3, 2), layout.Upright );
        AssertUpright( DesktopFrame.Upright( pixels, layout ) );
        for ( var index = 0; index < Upright.Length; index++ )
        {
            Assert.Equal( Upright[index], DesktopFrame.Sample( pixels, layout, index % 3, index / 3 ) );
        }
    }

    /// <summary>wlr-screencopy's y-invert stores rows bottom first: these rows are the memory order of the transformed buffer.</summary>
    [Theory]
    [InlineData( "Normal", "def abc" )]
    [InlineData( "Rotated90", "ad be cf" )]
    [InlineData( "Rotated180", "cba fed" )]
    public void YInvertedRowsAreReadBottomFirst( string transform, string buffer )
    {
        var rows = buffer.Split( ' ' );
        var layout = new CaptureLayout( rows[0].Length, rows.Length, rows[0].Length * 4, WlShm.FormatEnum.Argb8888, Enum.Parse<OutputTransform>( transform ),
            true );

        AssertUpright( DesktopFrame.Upright( Store( rows, layout ), layout ) );
    }

    /// <summary>RGBA formats swap red and blue; formats without alpha, and the desktop, are always opaque.</summary>
    [Theory]
    [InlineData( "Xrgb8888" )]
    [InlineData( "Argb8888" )]
    [InlineData( "Xbgr8888" )]
    [InlineData( "Abgr8888" )]
    public void EveryAcceptedFormatGivesOpaqueBgra( string format )
    {
        var layout = new CaptureLayout( 3, 2, 12, Enum.Parse<WlShm.FormatEnum>( format ), OutputTransform.Normal, false );

        var raster = DesktopFrame.Upright( Store( ["abc", "def"], layout, alpha: 0 ), layout );

        AssertUpright( raster );
    }

    /// <summary>
    /// Ten bits a colour are cut to eight, so a colour that the compositor widened from eight bits comes back as it was, by either way of
    /// widening it: repeating its top bits, or scaling it to the full range.
    /// </summary>
    [Theory]
    [InlineData( "Xrgb2101010", "Normal" )]
    [InlineData( "Argb2101010", "Normal" )]
    [InlineData( "Xbgr2101010", "Normal" )]
    [InlineData( "Abgr2101010", "Normal" )]
    [InlineData( "Xrgb2101010", "Rotated90" )]
    [InlineData( "Xbgr2101010", "Flipped270" )]
    public void ATenBitFormatGivesTheEightBitColours( string format, string transform )
    {
        const int levels = 256;
        var redFirst = format is "Xbgr2101010" or "Abgr2101010";
        var layout = new CaptureLayout( levels, 2, levels * 4 + 20, Enum.Parse<WlShm.FormatEnum>( format ), Enum.Parse<OutputTransform>( transform ), false );
        var buffer = new byte[layout.Stride * layout.BufferHeight];
        var (width, height) = layout.Upright;
        for ( var level = 0; level < levels; level++ )
        {
            var (repeated, scaled) = (( uint ) (level << 2 | level >> 6), ( uint ) Math.Round( level * 1023 / 255.0 ));
            for ( var line = 0; line < 2; line++ )
            {
                var (x, y) = width == levels ? (level, line) : (line, level);
                var (column, row) = CaptureOrientation.ToBuffer( x, y, width, height, layout.Transform, false );
                var (red, green, blue) = (line == 0 ? repeated : scaled, 1023 - repeated, 514u);
                var stored = redFirst ? red | green << 10 | blue << 20 : blue | green << 10 | red << 20;
                BinaryPrimitives.WriteUInt32LittleEndian( buffer.AsSpan( row * layout.Stride + column * 4 ), stored );
            }
        }

        var raster = DesktopFrame.Upright( buffer, layout );

        Assert.Equal( (width, height), (raster.Width, raster.Height) );
        for ( var index = 0; index < width * height; index++ )
        {
            var (x, y) = (index % width, index / width);
            var level = ( byte ) (width == levels ? x : y);
            var expected = new Rgba( level, ( byte ) (255 - level), 128 );

            Assert.Equal( expected, DesktopFrame.Sample( buffer, layout, x, y ) );
            Assert.Equal( [expected.B, expected.G, expected.R, 255], raster
                .Bgra.Slice( index * 4, 4 )
                .ToArray( ) );
        }
    }

    [Theory]
    [InlineData( 3840, 2160, 15360, true )]
    [InlineData( 3840, 2160, 15359, false )]
    [InlineData( 0, 2160, 0, false )]
    [InlineData( 8193, 8193, 8193 * 4, false )]
    [InlineData( 30000, 30000, int.MaxValue, false )]
    public void StorageAcceptsOnlyAStrideThatHoldsARowAndAnAllocationThatFits( int width, int height, int stride, bool valid ) =>
        Assert.Equal( valid, CaptureStorage.Valid( width, height, stride ) );

    // Every format at widths that fill whole 16-byte vectors and leave each tail length; any alpha byte, a padded stride.
    public static TheoryData<string, int> WideRows( )
    {
        var rows = new TheoryData<string, int>( );
        foreach ( var format in new[] { "Xrgb8888", "Argb8888", "Xbgr8888", "Abgr8888" } )
        {
            foreach ( var width in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 37 } )
            {
                rows.Add( format, width );
            }
        }

        return rows;
    }

    [Theory]
    [MemberData( nameof( WideRows ) )]
    public void WideRowsKeepEveryChannelAndBecomeOpaque( string format, int width )
    {
        const int height = 3;
        var layout = new CaptureLayout( width, height, width * 4 + 20, Enum.Parse<WlShm.FormatEnum>( format ), OutputTransform.Normal, false );
        var buffer = new byte[layout.Stride * height];
        new Random( width ).NextBytes( buffer );
        var redFirst = format is "Xbgr8888" or "Abgr8888";

        var bgra = DesktopFrame
            .Upright( buffer, layout )
            .Bgra.Span;

        for ( var y = 0; y < height; y++ )
        {
            for ( var x = 0; x < width; x++ )
            {
                var stored = buffer.AsSpan( y * layout.Stride + x * 4, 4 );
                byte[] expected = redFirst ? [stored[2], stored[1], stored[0], 255] : [stored[0], stored[1], stored[2], 255];
                Assert.Equal( expected, bgra
                    .Slice( (y * width + x) * 4, 4 )
                    .ToArray( ) );
            }
        }
    }

    /// <summary>Every transform, stored top or bottom first, with red or blue first; the buffer sizes include one pixel, one row and one column.</summary>
    public static TheoryData<string, bool, string> Orientations( )
    {
        var orientations = new TheoryData<string, bool, string>( );
        foreach ( var transform in Enum.GetNames<OutputTransform>( ) )
        {
            foreach ( var format in new[] { "Xrgb8888", "Xbgr8888" } )
            {
                orientations.Add( transform, false, format );
                orientations.Add( transform, true, format );
            }
        }

        return orientations;
    }

    /// <summary>The whole image is read in rows and steps, and one pixel on its own: both find the same pixel at every place.</summary>
    [Theory]
    [MemberData( nameof( Orientations ) )]
    public void TheWholeImageHasThePixelsReadOneByOne( string transform, bool yInvert, string format )
    {
        foreach ( var (width, height) in new[] { (1, 1), (1, 6), (6, 1), (13, 9), (32, 17) } )
        {
            var layout = new CaptureLayout( width, height, width * 4 + 20, Enum.Parse<WlShm.FormatEnum>( format ), Enum.Parse<OutputTransform>( transform ),
                yInvert );

            var buffer = new byte[layout.Stride * height];
            new Random( width * height ).NextBytes( buffer );

            var raster = DesktopFrame.Upright( buffer, layout );

            Assert.Equal( layout.Upright, (raster.Width, raster.Height) );
            var bgra = raster.Bgra.Span;
            for ( var index = 0; index < raster.Width * raster.Height; index++ )
            {
                var color = DesktopFrame.Sample( buffer, layout, index % raster.Width, index / raster.Width );
                Assert.Equal( [color.B, color.G, color.R, 255], bgra
                    .Slice( index * 4, 4 )
                    .ToArray( ) );
            }
        }
    }

    /// <summary>Stores each named upright pixel where the rows say, in memory order, in the layout's format, padding each row.</summary>
    private static byte[] Store( string[] rows, CaptureLayout layout, byte alpha = 255 )
    {
        var bytes = new byte[layout.Stride * layout.BufferHeight];
        Array.Fill( bytes, ( byte ) 0x5A );
        var swap = layout.Format is WlShm.FormatEnum.Abgr8888 or WlShm.FormatEnum.Xbgr8888;
        for ( var row = 0; row < rows.Length; row++ )
        {
            for ( var column = 0; column < rows[row].Length; column++ )
            {
                var color = Upright[rows[row][column] - 'a'];
                uint value = swap
                    ? ( uint ) (color.R | color.G << 8 | color.B << 16 | alpha << 24)
                    : ( uint ) (color.B | color.G << 8 | color.R << 16 | alpha << 24);

                BinaryPrimitives.WriteUInt32LittleEndian( bytes.AsSpan( row * layout.Stride + column * 4 ), value );
            }
        }

        return bytes;
    }

    private static void AssertUpright( RasterPixels raster )
    {
        Assert.Equal( (3, 2), (raster.Width, raster.Height) );
        var bgra = raster.Bgra.Span;
        for ( var index = 0; index < Upright.Length; index++ )
        {
            var color = Upright[index];
            Assert.Equal( [color.B, color.G, color.R, 255], bgra
                .Slice( index * 4, 4 )
                .ToArray( ) );
        }
    }
}
