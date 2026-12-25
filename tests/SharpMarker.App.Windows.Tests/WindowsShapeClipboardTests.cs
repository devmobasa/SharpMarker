using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Desktop;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Images;
using SkiaSharp;

namespace SharpMarker.App.Windows.Tests;

public sealed class WindowsShapeClipboardTests
{
    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task SeparateClipboardWorkersRoundTripEditableGeometryStyleAndImageBytes( )
    {
        var stop = TestContext.Current.CancellationToken;
        using var bitmap = new SKBitmap( 4, 3 );
        bitmap.Erase( SKColors.Orange );
        using var png = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        var admitted = ImageImporter.Admit( png.ToArray( ), stop );
        var asset = Assert.IsType<AssetInfo>( admitted.Asset );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 30 ), .2f ),
            Style = ToolSettings.Create( ).StyleFor( Tool.Pen ),
            Asset = asset.Id,
            Size = new( 100, 60 )
        };
        var content = new ShapeClipboardContent( Guid.NewGuid( ), 1, [image], [new( asset, admitted.Png! )] );
        var store = new ClipboardStore( );
        using ( var publisher = new WindowsClipboard( ( ) => new ShapeOwner( store ), Deadline ) )
        {
            var sender = new PreviewShapeClipboard( publisher, new( ) );
            Assert.True( await sender.CopyAsync( content, stop ) );
        }

        using var consumer = new WindowsClipboard( ( ) => new ShapeOwner( store ), Deadline );
        var receiver = new PreviewShapeClipboard( consumer, new( ) );
        Assert.Null( await consumer.ReadAsync( PreviewClipboardTypes.Images, stop ) );
        var result = await receiver.ReadAsync( stop );
        Assert.Null( result.Image );
        Assert.NotNull( result.Shapes );
        Assert.Equal( content.Instance, result.Shapes.Instance );
        Assert.Equal( content.Generation, result.Shapes.Generation );
        Assert.Equal( image, Assert.Single( result.Shapes.Shapes ) );
        var received = Assert.Single( result.Shapes.Assets );
        Assert.Equal( asset, received.Metadata );
        Assert.Equal( admitted.Png, received.Bytes.ToArray( ) );

        store.Png = png.ToArray( );
        Assert.Equal( ShapeClipboardCodec.Mime, (await consumer.ReadAsync( PreviewClipboardTypes.Paste, stop ))?.Type );
        Assert.Equal( store.Png, (await consumer.ReadAsync( PreviewClipboardTypes.Images, stop ))?.Bytes );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task WindowsPngCreatesAnImageObjectOrPage( bool scene )
    {
        using var bitmap = new SKBitmap( 4, 3 );
        bitmap.Erase( SKColors.Orange );
        using var png = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        var bytes = png.ToArray( );
        var padded = new byte[bytes.Length + 16];
        bytes.CopyTo( padded, 0 );
        padded.AsSpan( bytes.Length ).Fill( 0xA5 );
        var store = new ClipboardStore { Png = padded };
        using var clipboard = new WindowsClipboard( ( ) => new ShapeOwner( store ), Deadline );
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );

        session.Execute( scene ? CommandNames.PasteImageScene : CommandNames.PasteShapes );
        await session.ImageWork;

        Assert.Single( session.ImageAssets );
        if ( scene )
        {
            Assert.IsType<ImageBackground>( session.Snapshot.Document.Active.Background );
        }
        else
        {
            Assert.IsType<ImageShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );
        }
    }

    [Fact]
    public void OversizedNativePngIsRejectedBeforeCopying( )
    {
        var failure = Assert.Throws<PreviewClipboardException>( ( ) => WindowsClipboardPng.Decode( WindowsClipboardPng.MaximumNativeBytes + 1, 0 ) );
        Assert.Equal( WorkerNoticeId.PngTooManyBytes, failure.Notice );
    }

    [Theory]
    [InlineData( false, WorkerNoticeId.ShapeClipboardDamaged )]
    [InlineData( true, WorkerNoticeId.ShapeClipboardFormatUnsupported )]
    public async Task MalformedOrUnknownPayloadIsNeverReturnedAsEditableInk( bool changeSchemaVersion, WorkerNoticeId reason )
    {
        var stop = TestContext.Current.CancellationToken;
        var store = new ClipboardStore( );
        using var clipboard = new WindowsClipboard( ( ) => new ShapeOwner( store ), Deadline );
        var bytes = changeSchemaVersion ? UnknownSchemaVersion( stop ) : "malformed"u8.ToArray( );
        Assert.True( await clipboard.WriteAsync( new PreviewClipboardData( ShapeClipboardCodec.Mime, bytes ), stop ) );
        var reader = new PreviewShapeClipboard( clipboard, new( ) );
        var failure = await Assert.ThrowsAsync<PreviewClipboardException>( ( ) => reader.ReadAsync( stop ) );
        Assert.Equal( reason, failure.Notice );
    }

    [Fact]
    public void OversizedOrTruncatedNativeBlocksAreRejectedBeforeCopyingThePayload( )
    {
        var oversized = Assert.Throws<PreviewClipboardException>(
            ( ) => WindowsClipboardShapes.Decode( WindowsClipboardShapes.MaximumNativeBytes + 1, 0 ) );
        Assert.Equal( WorkerNoticeId.ShapeClipboardByteLimit, oversized.Notice );

        var header = Marshal.AllocHGlobal( sizeof( int ) );
        try
        {
            Marshal.WriteInt32( header, ShapeClipboardCodec.MaximumBytes + 1 );
            var lengthOverLimit = Assert.Throws<PreviewClipboardException>(
                ( ) => WindowsClipboardShapes.Decode( sizeof( int ), header ) );
            Assert.Equal( WorkerNoticeId.ShapeClipboardByteLimit, lengthOverLimit.Notice );

            Marshal.WriteInt32( header, 1 );
            var truncated = Assert.Throws<PreviewClipboardException>( ( ) => WindowsClipboardShapes.Decode( sizeof( int ), header ) );
            Assert.Equal( WorkerNoticeId.ShapeClipboardDamaged, truncated.Notice );
        }
        finally
        {
            Marshal.FreeHGlobal( header );
        }
    }

    private static byte[] UnknownSchemaVersion( CancellationToken stop )
    {
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Style = ToolSettings.Create( ).StyleFor( Tool.Pen ),
            Placement = new( new( 30, 40 ), .3f ),
            Size = new( 80, 50 )
        };
        var bytes = ShapeClipboardCodec.Encode( new( Guid.NewGuid( ), 1, [shape], [] ), stop );
        var json = JsonNode.Parse( bytes )!;
        json["schemaVersion"] = 999;

        return Encoding.UTF8.GetBytes( json.ToJsonString( ) );
    }

    private sealed class ClipboardStore
    {
        internal byte[]? Block { get; set; }

        internal byte[]? Png { get; set; }
    }

    private sealed class ShapeOwner( ClipboardStore store ) : IWindowsClipboard
    {
        public void WaitForWork( AutoResetEvent ready ) => ready.WaitOne( );

        public string? ReadText( ClipboardTransfer transfer ) => null;

        public void WriteText( string text, ClipboardTransfer transfer ) => throw new NotSupportedException( );

        public byte[]? ReadShapes( ClipboardTransfer transfer ) => ReadBlock( store.Block, WindowsClipboardShapes.Decode );

        public byte[]? ReadPng( ClipboardTransfer transfer ) => ReadBlock( store.Png, WindowsClipboardPng.Decode );

        private static byte[]? ReadBlock( byte[]? block, Func<nuint, nint, byte[]> decode )
        {
            if ( block is null )
            {
                return null;
            }

            var address = Marshal.AllocHGlobal( block.Length );
            try
            {
                Marshal.Copy( block, 0, address, block.Length );

                return decode( ( nuint ) block.Length, address );
            }
            finally
            {
                Marshal.FreeHGlobal( address );
            }
        }

        public void WriteShapes( byte[] bytes, ClipboardTransfer transfer )
        {
            // Keep trailing allocation padding to exercise the native framing.
            var block = new byte[WindowsClipboardShapes.SizeFor( bytes.Length ) + 16];
            block.AsSpan( ).Fill( 0xA5 );
            WindowsClipboardShapes.Pack( bytes, block );
            transfer.BeginPublication( );
            store.Block = block;
        }

        public void Dispose( )
        {
        }
    }

    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds( 10 );
}
