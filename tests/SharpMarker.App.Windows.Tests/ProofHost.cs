using SharpMarker.Desktop;

namespace SharpMarker.App.Windows.Tests;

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
    /// <param name="windowed">False shows the panel over the drawing overlay, as the proof starts by default.</param>
    /// <param name="dialogs">The file pickers the panel opens; the system's when null.</param>
    /// <param name="shortcutRegister">The global shortcut registrar, as the proof composes its hotkeys; none when null.</param>
    internal ProofHost( string folderPrefix, Func<IWindowsClipboard>? nativeClipboard = null, bool windowed = true, IPreviewDialogs? dialogs = null,
        PreviewShortcutRegister? shortcutRegister = null )
    {
        _folder = Directory.CreateTempSubdirectory( folderPrefix );
        _clipboard = StartClipboard( nativeClipboard );

        PreviewPanel? panel = null;
        var sessionServices = new PreviewSessionServices
        {
            ImageClipboard = new WindowsImageClipboard( ( ) => panel?.Clipboard ),
            ShapeClipboard = _clipboard,
            DisplayCapture = new WindowsDisplayCapture( ),
            DisplayTextRecognizer = WindowsTextRecognition.Create( Environment.GetEnvironmentVariable( WindowsTextRecognition.EngineEnvironment ),
                AppContext.BaseDirectory )
        };

        Session = new PreviewSession( sessionServices );

        _displays = new WindowsDisplays( ( ) => panel, ProofPassthrough.Window, ( ) => Session.Target, ( ) => Session.Controller.PassingThrough,
            _ => { } );

        var panelOptions = new PreviewPanelOptions( windowed )
        {
            SettingsPath = Path.Combine( _folder.FullName, ProofNames.SettingsFile ),
            ProfileAvailable = false
        };

        var panelServices = new PreviewPanelServices
        {
            Dialogs = dialogs,
            Displays = _displays,
            Clipboard = _clipboard,
            ShortcutRegister = shortcutRegister
        };

        panel = new PreviewPanel( panelOptions, ( ) => { }, Session, panelServices );

        Panel = panel;
    }

    internal PreviewSession Session { get; }

    internal PreviewPanel Panel { get; }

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
