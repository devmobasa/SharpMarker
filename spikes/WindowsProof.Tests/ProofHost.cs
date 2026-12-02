using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>
/// The Windows proof's panel and session, composed with the proof's own clipboard, displays, display capture and display text recognition
/// as <c>ProofApplication</c> composes them, with the panel's settings in a temporary folder.
/// </summary>
internal sealed class ProofHost : IDisposable
{
    private readonly DirectoryInfo _folder;

    private readonly WindowsClipboard _clipboard;

    private readonly WindowsDisplays _displays;

    /// <summary>How long a controlled clipboard transfer may take, as long as the real clipboard's.</summary>
    private const int ClipboardTimeoutSeconds = 2;

    /// <param name="nativeClipboard">The system clipboard the proof's clipboard transport talks to; the real one when null.</param>
    internal ProofHost( string folderPrefix, Func<IWindowsClipboard>? nativeClipboard = null )
    {
        _folder = Directory.CreateTempSubdirectory( folderPrefix );
        _clipboard = StartClipboard( nativeClipboard );

        PreviewPanel? panel = null;
        Session = new PreviewSession( imageClipboard: new WindowsImageClipboard( ( ) => panel?.Clipboard ), shapeClipboard: _clipboard,
            displayCapture: new WindowsDisplayCapture( ) )
        {
            DisplayTextRecognizer = WindowsTextRecognition.Create( Environment.GetEnvironmentVariable( WindowsTextRecognition.EngineEnvironment ),
                AppContext.BaseDirectory )
        };

        _displays = new WindowsDisplays( ( ) => panel, ProofPassthrough.Window, ( ) => Session.Target, ( ) => Session.Controller.PassingThrough,
            _ => { } );

        panel = new PreviewPanel( true, ( ) => { }, Session, settingsPath: Path.Combine( _folder.FullName, ProofNames.SettingsFile ), displays: _displays,
            clipboard: _clipboard, profileAvailable: false );
        Panel = panel;
    }

    internal PreviewSession Session { get; }

    internal PreviewPanel Panel { get; }

    internal IPreviewDisplays Displays => _displays;

    internal string Folder => _folder.FullName;

    private static WindowsClipboard StartClipboard( Func<IWindowsClipboard>? native )
    {
        if ( native is null )
        {
            return WindowsClipboard.Start( );
        }

        return new( native, TimeSpan.FromSeconds( ClipboardTimeoutSeconds ) );
    }

    public void Dispose( )
    {
        try
        {
            Panel.Dispose( );
            Panel.Close( );
            _folder.Delete( recursive: true );
        }
        finally
        {
            ReleaseServices( );
        }
    }

    /// <summary>Releases the services in reverse order of creation, each one even when releasing an earlier one throws.</summary>
    private void ReleaseServices( )
    {
        try
        {
            _displays.Dispose( );
        }
        finally
        {
            try
            {
                Session.Dispose( );
            }
            finally
            {
                _clipboard.Dispose( );
            }
        }
    }
}
