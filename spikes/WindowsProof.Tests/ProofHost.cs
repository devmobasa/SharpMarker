using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>
/// The Windows proof's panel and session, composed with the proof's own clipboard, displays and display capture as
/// <c>ProofApplication</c> composes them, with the panel's settings in a temporary folder.
/// </summary>
internal sealed class ProofHost : IDisposable
{
    private readonly DirectoryInfo _folder;

    private readonly WindowsClipboard _clipboard;

    private readonly WindowsDisplays _displays;

    internal ProofHost( string folderPrefix )
    {
        _folder = Directory.CreateTempSubdirectory( folderPrefix );
        _clipboard = WindowsClipboard.Start( );

        PreviewPanel? panel = null;
        Session = new PreviewSession( imageClipboard: new WindowsImageClipboard( ( ) => panel?.Clipboard ), shapeClipboard: _clipboard,
            displayCapture: new WindowsDisplayCapture( ) );

        _displays = new WindowsDisplays( ( ) => panel, ProofPassthrough.Window, ( ) => Session.Target, ( ) => Session.Controller.PassingThrough,
            _ => { } );

        panel = new PreviewPanel( true, ( ) => { }, Session, settingsPath: Path.Combine( _folder.FullName, ProofNames.SettingsFile ), displays: _displays,
            clipboard: _clipboard, profileAvailable: false );
        Panel = panel;
    }

    internal PreviewSession Session { get; }

    internal PreviewPanel Panel { get; }

    internal string Folder => _folder.FullName;

    public void Dispose( )
    {
        Panel.Dispose( );
        Panel.Close( );
        _folder.Delete( recursive: true );
        _displays.Dispose( );
        Session.Dispose( );
        _clipboard.Dispose( );
    }
}
