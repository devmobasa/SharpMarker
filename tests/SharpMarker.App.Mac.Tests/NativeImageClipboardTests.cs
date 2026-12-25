using System.Buffers.Binary;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.App.Mac.Tests;

public sealed class NativeImageClipboardTests
{
    /// <summary>Named pasteboards the tests create, apart from the general one.</summary>
    private const string TestPasteboardPrefix = "cs.wayscriber.tests.";

    [Fact]
    [Trait( "Category", "Mac" )]
    public async Task TiffClipboardPixelsConvertToAdmittedPngWithoutAPasteboard( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "This test exercises macOS behaviour." );

        var png = await Task.Run( ( ) => MacImagePasteboard.PreparePng( MacImagePasteboard.PrepareTiff( TestImages.Png( ) ) ) );
        using var bitmap = SKBitmap.Decode( png );
        Assert.Equal( 8, bitmap.Width );
        Assert.Equal( 6, bitmap.Height );
        Assert.Equal( SKColors.Red, bitmap.GetPixel( 3, 2 ) );
    }

    [Fact]
    [Trait( "Category", "Mac" )]
    public void OversizedTiffHeaderIsRefusedBeforeBitmapConversion( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "This test exercises macOS behaviour." );

        var tiff = MacImagePasteboard.PrepareTiff( TestImages.Png( ) );
        SetTiffDimension( tiff, TiffFields.WidthTag, TiffFields.OversizedAxis );
        SetTiffDimension( tiff, TiffFields.HeightTag, TiffFields.OversizedAxis );

        Assert.Throws<InvalidDataException>( ( ) => MacImagePasteboard.PreparePng( tiff ) );
    }

    [Fact]
    [Trait( "Category", "Mac" )]
    public async Task WorkerPreparesTiffWithoutAccessingThePasteboardServer( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "This test exercises macOS behaviour." );

        var png = TestImages.Png( );
        var tiff = await Task.Run( ( ) => MacImagePasteboard.PrepareTiff( png ) );
        Assert.Equal( 8u, TiffDimension( tiff, TiffFields.WidthTag ) );
        Assert.Equal( 6u, TiffDimension( tiff, TiffFields.HeightTag ) );
    }

    /// <summary>A clipboard holding only a TIFF pastes as an image: the Mac transport converts it to PNG on the session's worker.</summary>
    [AvaloniaFact]
    [Trait( "Category", "Mac" )]
    public async Task ATiffOnlyClipboardPastesAsAnImageThroughTheMacTransport( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "This test exercises macOS behaviour." );

        var board = new MacImagePasteboard( $"{TestPasteboardPrefix}{Guid.NewGuid( )}" );
        var tiff = MacImagePasteboard.PrepareTiff( TestImages.Png( ) );

        using var session = new PreviewSession( new PreviewSessionServices
        {
            Time = new ReadinessTestTime( ),
            ShapeClipboard = new MacShapeClipboard( board )
        } );

        var published = false;
        try
        {
            try
            {
                board.WriteRepresentation( "public.tiff", tiff );
                published = true;
            }
            catch ( InvalidOperationException error ) when ( error.Message == "The native image clipboard is unavailable." )
            {
                Assert.Skip( "The sandbox cannot reach the macOS pasteboard server; native clipboard acceptance remains pending." );
            }

            session.Execute( CommandNames.PasteShapes );
            await session.ImageWork;

            var image = Assert.IsType<ImageShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );
            Assert.Equal( new Size2( 8, 6 ), image.Size );
        }
        finally
        {
            if ( published )
            {
                board.ReleaseTemporary( );
            }
        }
    }

    [AvaloniaFact]
    [Trait( "Category", "Mac" )]
    public async Task NamedPasteboardPublishesPngTiffAndEditableData( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "This test exercises macOS behaviour." );

        var board = new MacImagePasteboard( $"{TestPasteboardPrefix}{Guid.NewGuid( )}" );
        var png = TestImages.Png( );
        var published = false;
        try
        {
            try
            {
                board.WriteImage( png, MacImagePasteboard.PrepareTiff( png ) );
                published = true;
            }
            catch ( InvalidOperationException error ) when ( error.Message == "The native image clipboard is unavailable." )
            {
                Assert.Skip( "The sandbox cannot reach the macOS pasteboard server; native clipboard acceptance remains pending." );
            }

            Assert.Equal( png, board.ReadRepresentation( "public.png" ) );
            var tiff = board.ReadRepresentation( "public.tiff" );
            Assert.NotEmpty( tiff );
            Assert.True( tiff.AsSpan( 0, 4 ).SequenceEqual( new byte[] { 73, 73, 42, 0 } ) ||
                         tiff.AsSpan( 0, 4 ).SequenceEqual( new byte[] { 77, 77, 0, 42 } ) );
            using var bitmap = SKBitmap.Decode( board.ReadRepresentation( "public.png" ) );
            Assert.NotNull( bitmap );
            Assert.Equal( 8, bitmap.Width );
            Assert.Equal( 6, bitmap.Height );
            Assert.Equal( SKColors.Red, bitmap.GetPixel( 3, 2 ) );
            var transport = new MacShapeClipboard( board );
            var stop = TestContext.Current.CancellationToken;
            var read = await transport.ReadAsync( PreviewClipboardTypes.Paste, stop );
            Assert.Equal( "image/png", read?.Type );
            Assert.Equal( png, read?.Bytes );
            var previous = await transport.FingerprintAsync( stop );

            Assert.True( await transport.WriteAsync( new( "application/x-wayscriber-shapes", png ), stop ) );
            Assert.Equal( png, board.ReadRepresentation( "cs.wayscriber.shapes" ) );

            var reader = new MacShapeClipboard( board );
            read = await reader.ReadAsync( PreviewClipboardTypes.Paste, stop );
            Assert.Equal( "application/x-wayscriber-shapes", read?.Type );
            Assert.Equal( png, read?.Bytes );
            Assert.Equal( 1, board.ItemCount );
            Assert.NotEqual( previous, await transport.FingerprintAsync( stop ) );
        }
        finally
        {
            if ( published )
            {
                board.ReleaseTemporary( );
            }
        }
    }

    private static uint TiffDimension( byte[] bytes, ushort dimension )
    {
        var little = bytes[0] == TiffFields.LittleEndianByte;
        var offset = checked(( int ) Read32( bytes.AsSpan( TiffFields.DirectoryOffsetBytes ), little ));
        var entries = Read16( bytes.AsSpan( offset ), little );
        for ( var index = 0; index < entries; index++ )
        {
            var entry = bytes.AsSpan( offset + TiffFields.CountBytes + index * TiffFields.EntryBytes );
            if ( Read16( entry, little ) == dimension )
            {
                var value = entry[TiffFields.ValueOffsetBytes..];
                if ( Read16( entry[TiffFields.TypeOffsetBytes..], little ) == TiffFields.ShortType )
                {
                    return Read16( value, little );
                }

                return Read32( value, little );
            }
        }

        throw new InvalidDataException( "TIFF dimension tag missing" );
    }

    private static void SetTiffDimension( byte[] bytes, ushort dimension, ushort value )
    {
        var little = bytes[0] == TiffFields.LittleEndianByte;
        var offset = checked(( int ) Read32( bytes.AsSpan( TiffFields.DirectoryOffsetBytes ), little ));
        var entries = Read16( bytes.AsSpan( offset ), little );
        for ( var index = 0; index < entries; index++ )
        {
            var entry = bytes.AsSpan( offset + TiffFields.CountBytes + index * TiffFields.EntryBytes );
            if ( Read16( entry, little ) != dimension )
            {
                continue;
            }

            var destination = entry[TiffFields.ValueOffsetBytes..];
            if ( Read16( entry[TiffFields.TypeOffsetBytes..], little ) == TiffFields.ShortType )
            {
                Write16( destination, value, little );
            }
            else if ( little )
            {
                BinaryPrimitives.WriteUInt32LittleEndian( destination, value );
            }
            else
            {
                BinaryPrimitives.WriteUInt32BigEndian( destination, value );
            }

            return;
        }

        throw new InvalidDataException( "TIFF dimension tag missing" );
    }

    private static void Write16( Span<byte> destination, ushort value, bool little )
    {
        if ( little )
        {
            BinaryPrimitives.WriteUInt16LittleEndian( destination, value );
        }
        else
        {
            BinaryPrimitives.WriteUInt16BigEndian( destination, value );
        }
    }

    private static ushort Read16( ReadOnlySpan<byte> bytes, bool little )
    {
        if ( little )
        {
            return BinaryPrimitives.ReadUInt16LittleEndian( bytes );
        }

        return BinaryPrimitives.ReadUInt16BigEndian( bytes );
    }

    private static uint Read32( ReadOnlySpan<byte> bytes, bool little )
    {
        if ( little )
        {
            return BinaryPrimitives.ReadUInt32LittleEndian( bytes );
        }

        return BinaryPrimitives.ReadUInt32BigEndian( bytes );
    }

    private static class TiffFields
    {
        internal const ushort WidthTag = 256;

        internal const ushort HeightTag = 257;

        internal const byte LittleEndianByte = 73;

        internal const int DirectoryOffsetBytes = 4;

        internal const int CountBytes = 2;

        internal const int EntryBytes = 12;

        internal const int TypeOffsetBytes = 2;

        internal const int ValueOffsetBytes = 8;

        internal const ushort ShortType = 3;

        internal const ushort OversizedAxis = 20_000;
    }
}
