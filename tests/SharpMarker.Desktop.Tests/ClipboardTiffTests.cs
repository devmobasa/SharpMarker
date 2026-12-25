using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Desktop.Tests;

/// <summary>
/// A TIFF image on the clipboard pastes through the transport that handed it over: that transport converts it to PNG, and one that
/// cannot convert TIFF refuses it without the session reaching for a platform's converter.
/// </summary>
public sealed class ClipboardTiffTests
{
    private static readonly byte[] Tiff = [73, 73, 42, 0];

    [AvaloniaFact]
    public async Task TheTransportConvertsATiffImageItHandedOver( )
    {
        var transport = new TiffTransport( );
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = transport } );

        session.Execute( CommandNames.PasteShapes );
        await session.ImageWork;

        Assert.Equal( Tiff, transport.Converted );
        Assert.NotEqual( Environment.CurrentManagedThreadId, transport.ConvertedOn );
        Assert.IsType<ImageShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );
    }

    [AvaloniaFact]
    public async Task ATransportThatCannotConvertTiffRefusesIt( )
    {
        var transport = new ImageClipboardTests.ShapeTransport { Data = new( PreviewClipboardTypes.Tiff, Tiff ) };
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = transport } );

        session.Execute( CommandNames.PasteShapes );
        await session.ImageWork;

        Assert.Empty( session.Snapshot.Document.Active.Shapes );
        Assert.Empty( session.ImageAssets );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );
    }

    private sealed class TiffTransport : IPreviewShapeClipboard
    {
        internal byte[]? Converted { get; private set; }

        internal int ConvertedOn { get; private set; }

        public Task<PreviewClipboardData?> ReadAsync( IReadOnlyList<string> types, CancellationToken stop ) =>
            Task.FromResult<PreviewClipboardData?>( new( PreviewClipboardTypes.Tiff, Tiff ) );

        public Task<bool> WriteAsync( PreviewClipboardData data, CancellationToken stop ) => Task.FromResult( false );

        public Task<string?> FingerprintAsync( CancellationToken stop ) => Task.FromResult<string?>( null );

        public byte[] ConvertTiffToPng( ReadOnlyMemory<byte> tiff )
        {
            Converted = tiff.ToArray( );
            ConvertedOn = Environment.CurrentManagedThreadId;

            return TestImages.Png( );
        }
    }
}
