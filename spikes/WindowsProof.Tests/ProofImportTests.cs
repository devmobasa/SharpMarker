using Avalonia.Controls;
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

    /// <summary>
    /// Around a file dialog the overlay panel opens, the proof's displays host leaves the panel's window level as it was configured: Windows
    /// needs nothing there, where macOS lowers the panel.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task TheOverlayPanelKeepsItsWindowLevelAroundAFileDialog( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        var dialogs = new PdfPicker( );
        using var proof = new ProofHost( "wayscriber-proof-dialog", windowed: false, dialogs: dialogs );
        dialogs.Panel = proof.Panel;
        proof.Panel.Show( );
        var configured = proof.Panel.Topmost;

        proof.Session.Execute( CommandNames.ImportPdf );
        await proof.Session.PdfWork;

        Assert.True( configured );
        Assert.Equal( [true], dialogs.TopmostDuringPicks );
        Assert.True( proof.Panel.Topmost );
    }

    /// <summary>
    /// The proof composes its own hotkey registrar; a panel composed without one, as this host is, says that global shortcuts are not
    /// available yet in the Windows build, where it used to call macOS's hotkey API.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task WithoutARegistrarTheWindowsBuildSaysGlobalShortcutsAreNotAvailableYet( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var proof = new ProofHost( "wayscriber-proof-shortcut" );

        await proof.Panel.Shortcuts.InitializeShortcutAsync( readSaved: false );

        Assert.Contains( $"global shortcuts are not available yet in {BuildInfo.ProductName} for Windows", proof.Panel.ShortcutStatus,
            StringComparison.Ordinal );
    }

    /// <summary>
    /// With the proof's hotkeys on a deterministic backend, the panel registers its drawing shortcut through them; a refusal names the
    /// Windows error rather than the build's lack of shortcuts.
    /// </summary>
    [AvaloniaTheory]
    [Trait( "Category", "Windows" )]
    [InlineData( 0 )]
    [InlineData( 1409 )]
    public async Task ThePanelRegistersItsDrawingShortcutThroughTheProofsHotkeys( int answer )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        var registrations = new List<int>( );
        using var hotkeys = new WindowsHotkeys( ( id, _, _ ) => Answer( registrations, id, answer ), _ => 0, _ => false );
        using var proof = new ProofHost( "wayscriber-proof-hotkeys", shortcutRegister: hotkeys.TryRegister );

        await proof.Panel.Shortcuts.InitializeShortcutAsync( readSaved: false );

        var registered = proof.Panel.Shortcuts.RegisteredShortcut( PreviewShortcutAction.Toggle );
        Assert.Single( registrations );
        Assert.Equal( answer == 0 ? PreviewShortcut.Default : null, registered );
        Assert.DoesNotContain( "not available yet", proof.Panel.ShortcutStatus, StringComparison.Ordinal );
        Assert.Equal( answer != 0, proof.Panel.ShortcutStatus.Contains( $"Windows error {answer}", StringComparison.Ordinal ) );
    }

    private static int Answer( List<int> registrations, int id, int answer )
    {
        registrations.Add( id );

        return answer;
    }

    private static byte[] Png( )
    {
        using var bitmap = new SKBitmap( 8, 6 );
        bitmap.Erase( SKColors.Red );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, PngQuality );

        return encoded.ToArray( );
    }

    private const int PngQuality = 100;

    /// <summary>A PDF picker that notes the panel's window level while it is open, then chooses nothing.</summary>
    private sealed class PdfPicker : IPreviewDialogs, IPreviewPdfPicker
    {
        internal Window? Panel { get; set; }

        internal List<bool> TopmostDuringPicks { get; } = [];

        public Task<string?> OpenPdfAsync( Window owner )
        {
            TopmostDuringPicks.Add( Panel!.Topmost );

            return Task.FromResult<string?>( null );
        }

        public Task<string?> OpenDrawingAsync( Window owner ) => throw new InvalidOperationException( );

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) =>
            throw new InvalidOperationException( );

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner ) => throw new InvalidOperationException( );
    }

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
