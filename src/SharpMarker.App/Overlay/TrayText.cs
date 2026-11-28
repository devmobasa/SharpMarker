using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Services.Tray;

namespace SharpMarker.App;

/// <summary>Menu labels, state captions and tooltip messages for the daemon tray.</summary>
internal abstract class TrayText
{
    internal static TrayText English { get; } = new EnglishTrayText( );

    internal abstract string LiveState( bool shown, string board, int page, int count );

    internal abstract string TrayShowOverlay { get; }

    internal abstract string TrayHideOverlay { get; }

    internal abstract string TrayInterfaceLanguage { get; }

    internal abstract string TraySettings { get; }

    internal abstract string TrayGoLive { get; }

    internal abstract string TrayFreeze { get; }

    internal abstract string TrayAbout { get; }

    internal abstract string TrayCheckUpdates { get; }

    internal abstract string TrayQuitAndSave { get; }

    internal abstract string TrayQuit { get; }

    internal abstract string TrayCapture { get; }

    internal abstract string TrayCaptureFullScreen { get; }

    internal abstract string TrayCaptureActiveWindow { get; }

    internal abstract string TrayCaptureRegion { get; }

    internal abstract string TrayHelp { get; }

    internal abstract string TrayCommandPalette { get; }

    internal abstract string TraySessionSettings { get; }

    internal abstract string TrayOpenConfigFile { get; }

    internal abstract string TrayOpenLogFolder { get; }

    internal abstract string TrayCopyDebugInfo { get; }

    internal abstract IReadOnlyDictionary<TrayIconState, string> States { get; }

    internal abstract string Description( TrayIconState state, string board, int number, int count, string page );

    internal abstract string UpdateAvailable( string version );

    /// <summary>Why a file or folder the tray points at cannot be opened: it is not there, and the tray creates nothing.</summary>
    internal abstract string Missing( string path );

    internal abstract string ConfigFileNotOpened( string reason );

    internal abstract string LogFolderNotOpened( string reason );

    internal abstract string ReleasePageNotOpened( string reason );
}

internal sealed class EnglishTrayText : TrayText
{
    private readonly string _liveState;

    private readonly string _description;

    private readonly string _updateAvailable;

    private readonly string _missing;

    private readonly string _configFileNotOpened;

    private readonly string _logFolderNotOpened;

    private readonly string _releasePageNotOpened;

    internal EnglishTrayText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        TrayShowOverlay = transform( "Show overlay" );
        TrayHideOverlay = transform( "Hide overlay" );
        TrayInterfaceLanguage = transform( "Interface language…" );
        TraySettings = transform( "Settings…" );
        TrayGoLive = transform( "Go live" );
        TrayFreeze = transform( "Freeze" );
        TrayAbout = transform( "About Wayscriber" );
        TrayCheckUpdates = transform( "Check for updates" );
        TrayQuitAndSave = transform( "Quit (save and stop)" );
        TrayQuit = transform( "Quit" );
        TrayCapture = transform( "Capture" );
        TrayCaptureFullScreen = transform( "Full screen" );
        TrayCaptureActiveWindow = transform( "Active window" );
        TrayCaptureRegion = transform( "Region" );
        TrayHelp = transform( "Help" );
        TrayCommandPalette = transform( "Command palette…" );
        TraySessionSettings = transform( "Session settings…" );
        TrayOpenConfigFile = transform( "Open config file" );
        TrayOpenLogFolder = transform( "Open log folder" );
        TrayCopyDebugInfo = transform( "Copy debug info" );
        _liveState = transform( "{0} · {1} · page {2} of {3}" );
        _description = transform( "{0} · {1} · Page {2}/{3} · {4}" );
        _updateAvailable = transform( "Update available: {0}" );
        _missing = transform( "{0} does not exist" );
        _configFileNotOpened = transform( "Could not open the config file: {0}" );
        _logFolderNotOpened = transform( "Could not open the log folder: {0}" );
        _releasePageNotOpened = transform( "Could not open the release page: {0}" );
        States = new Dictionary<TrayIconState, string>
        {
            [TrayIconState.Hidden] = transform( "Hidden" ),
            [TrayIconState.Shown] = transform( "Shown" ),
            [TrayIconState.Passthrough] = transform( "Passthrough" ),
            [TrayIconState.Frozen] = transform( "Frozen" ),
            [TrayIconState.Drawing] = transform( "Drawing" )
        }.ToFrozenDictionary( );
    }

    internal override string LiveState( bool shown, string board, int page, int count ) =>
        string.Format( CultureInfo.InvariantCulture, _liveState, States[shown ? TrayIconState.Shown : TrayIconState.Hidden], board, page, count );

    internal override string TrayShowOverlay { get; }

    internal override string TrayHideOverlay { get; }

    internal override string TrayInterfaceLanguage { get; }

    internal override string TraySettings { get; }

    internal override string TrayGoLive { get; }

    internal override string TrayFreeze { get; }

    internal override string TrayAbout { get; }

    internal override string TrayCheckUpdates { get; }

    internal override string TrayQuitAndSave { get; }

    internal override string TrayQuit { get; }

    internal override string TrayCapture { get; }

    internal override string TrayCaptureFullScreen { get; }

    internal override string TrayCaptureActiveWindow { get; }

    internal override string TrayCaptureRegion { get; }

    internal override string TrayHelp { get; }

    internal override string TrayCommandPalette { get; }

    internal override string TraySessionSettings { get; }

    internal override string TrayOpenConfigFile { get; }

    internal override string TrayOpenLogFolder { get; }

    internal override string TrayCopyDebugInfo { get; }

    internal override IReadOnlyDictionary<TrayIconState, string> States { get; }

    internal override string Description( TrayIconState state, string board, int number, int count, string page ) =>
        string.Format( CultureInfo.InvariantCulture, _description, States[state], board, number, count, page );

    internal override string UpdateAvailable( string version ) => string.Format( CultureInfo.InvariantCulture, _updateAvailable, version );

    internal override string Missing( string path ) => string.Format( CultureInfo.InvariantCulture, _missing, path );

    internal override string ConfigFileNotOpened( string reason ) => string.Format( CultureInfo.InvariantCulture, _configFileNotOpened, reason );

    internal override string LogFolderNotOpened( string reason ) => string.Format( CultureInfo.InvariantCulture, _logFolderNotOpened, reason );

    internal override string ReleasePageNotOpened( string reason ) => string.Format( CultureInfo.InvariantCulture, _releasePageNotOpened, reason );
}
