using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.DesktopPreview;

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
}
