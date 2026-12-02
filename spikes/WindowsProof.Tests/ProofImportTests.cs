using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.DesktopPreview;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>
/// The native helpers that shared preview code reaches through the platform's composition give their Windows result through the proof's
/// panel and session: a portable result, or "not available yet" in the Windows build.
/// </summary>
public sealed class ProofImportTests
{
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task PdfImportIsNotAvailableYetInTheWindowsBuild( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var proof = new ProofHost( "wayscriber-proof-pdf" );
        var session = proof.Session;
        session.PdfFileRequested = _ => Task.FromResult<string?>( Path.Combine( proof.Folder, "Chosen.pdf" ) );
        var boards = session.Snapshot.Document.Boards;

        session.Execute( CommandNames.ImportPdf );
        await session.PdfWork;

        Assert.Equal( $"PDF import is not available yet in {BuildInfo.ProductName} for Windows.", session.Controller.State.Notices.Text );
        Assert.Equal( boards, session.Snapshot.Document.Boards );
    }

    /// <summary>
    /// Pasting goes through the proof's clipboard transport, which hands over PNG and never TIFF, so the image arrives without any TIFF
    /// conversion.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task APastedImageArrivesAsPngThroughTheProofsClipboard( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        var native = new PngClipboard( Png( ) );
        using var proof = new ProofHost( "wayscriber-proof-paste", ( ) => native );
        var session = proof.Session;

        session.Execute( CommandNames.PasteShapes );
        await session.ImageWork;

        var image = Assert.IsType<ImageShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );
        Assert.Equal( new Size2( 8, 6 ), image.Size );
        Assert.Equal( 1, native.PngReads );
    }

    /// <summary>The proof's clipboard never hands over a TIFF, and refuses to convert one rather than reaching for AppKit.</summary>
    [Fact]
    [Trait( "Category", "Windows" )]
    public void TheProofsClipboardRefusesToConvertTiff( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var clipboard = WindowsClipboard.Start( );
        IPreviewShapeClipboard transport = clipboard;

        Assert.Throws<InvalidDataException>( ( ) => transport.ConvertTiffToPng( new byte[] { 73, 73, 42, 0 } ) );
    }

    /// <summary>The proof's displays host leaves the panel's window level alone around a file dialog, as Windows needs nothing there.</summary>
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public void TheProofsDisplaysLeaveThePanelAloneAroundAFileDialog( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var proof = new ProofHost( "wayscriber-proof-dialog" );
        var topmost = proof.Panel.Topmost;

        proof.Displays.SetPanelDialogMode( proof.Panel, true );
        proof.Displays.SetPanelDialogMode( proof.Panel, false );

        Assert.Equal( topmost, proof.Panel.Topmost );
    }

    private static byte[] Png( )
    {
        using var bitmap = new SKBitmap( 8, 6 );
        bitmap.Erase( SKColors.Red );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, PngQuality );

        return encoded.ToArray( );
    }

    private const int PngQuality = 100;

    /// <summary>A system clipboard holding one PNG image and nothing else.</summary>
    private sealed class PngClipboard( byte[] png ) : IWindowsClipboard
    {
        internal int PngReads { get; private set; }

        public void WaitForWork( AutoResetEvent ready ) => ready.WaitOne( );

        public string? ReadText( ClipboardTransfer transfer ) => null;

        public void WriteText( string text, ClipboardTransfer transfer )
        {
            throw new NotSupportedException( );
        }

        public byte[]? ReadShapes( ClipboardTransfer transfer ) => null;

        public byte[]? ReadPng( ClipboardTransfer transfer )
        {
            PngReads++;

            return png;
        }

        public void WriteShapes( byte[] bytes, ClipboardTransfer transfer )
        {
            throw new NotSupportedException( );
        }

        public void Dispose( )
        {
        }
    }
}
