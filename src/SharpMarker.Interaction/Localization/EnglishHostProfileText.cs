using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class EnglishHostProfileText : HostProfileText
{
    private readonly string _notLoaded;

    private readonly string _notReloaded;

    private readonly string _notSaved;

    private readonly string _tourStaysOff;

    private readonly string _fileKept;

    private readonly string _fileNotSaved;

    private readonly string _stylesNotSaved;

    private readonly string _originalKept;

    private readonly string _defaultsWithCopy;

    private readonly string _defaultsUntilFixed;

    private readonly string _unreadable;

    public EnglishHostProfileText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Settings = TextTables.Translate( SettingsTable, transform );
        _notLoaded = transform( "Could not load the settings. {0}" );
        _notReloaded = transform( "Could not reload the settings. {0}" );
        _notSaved = transform( "Could not save the {0}. {1}" );
        _tourStaysOff = transform( "{0} could not be used and is kept unchanged; the tour stays off ({1})." );
        ReloadedMeanwhile = transform( "Settings changed during reload; retry the edit against the reloaded profile." );
        _fileKept = transform( "{0} is kept unchanged; fix or remove it to save again." );
        _fileNotSaved = transform( "{0} could not be saved: {1}." );
        _stylesNotSaved = transform( "The style library cannot be saved: {0}" );
        _originalKept = transform( "{0} could not be used and its original bytes were kept ({1})." );
        _defaultsWithCopy = transform( "{0} could not be used, so its defaults apply; a copy is kept as {1} ({2})." );
        _defaultsUntilFixed = transform( "{0} could not be used and is kept unchanged; its defaults apply until it is fixed ({1})." );
        _unreadable = transform( "The Windows profile could not be read consistently ({0})." );
        Busy = transform( "A Windows settings file is changing or held by another process." );
    }

    public override FrozenDictionary<HostSetting, string> Settings { get; }

    public override string NotLoaded( string reason ) => string.Format( CultureInfo.InvariantCulture, _notLoaded, reason );

    public override string NotReloaded( string reason ) => string.Format( CultureInfo.InvariantCulture, _notReloaded, reason );

    public override string NotSaved( string setting, string reason ) => string.Format( CultureInfo.InvariantCulture, _notSaved, setting, reason );

    public override string TourStaysOff( string file, string problem ) => string.Format( CultureInfo.InvariantCulture, _tourStaysOff, file, problem );

    public override string ReloadedMeanwhile { get; }

    public override string FileKept( string file ) => string.Format( CultureInfo.InvariantCulture, _fileKept, file );

    public override string FileNotSaved( string file, string problem ) => string.Format( CultureInfo.InvariantCulture, _fileNotSaved, file, problem );

    public override string StylesNotSaved( string problem ) => string.Format( CultureInfo.InvariantCulture, _stylesNotSaved, problem );

    public override string OriginalKept( string file, string problem ) => string.Format( CultureInfo.InvariantCulture, _originalKept, file, problem );

    public override string DefaultsWithCopy( string file, string copy, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, _defaultsWithCopy, file, copy, problem );

    public override string DefaultsUntilFixed( string file, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, _defaultsUntilFixed, file, problem );

    public override string Unreadable( string problem ) => string.Format( CultureInfo.InvariantCulture, _unreadable, problem );

    public override string Busy { get; }

    private static Dictionary<HostSetting, string> SettingsTable => new( )
    {
        [HostSetting.Toolbar] = "toolbar",
        [HostSetting.Overlay] = "overlay choices",
        [HostSetting.PaletteRecents] = "palette recents",
        [HostSetting.Configuration] = "settings",
        [HostSetting.Styles] = "styles",
        [HostSetting.TourProgress] = "tour progress",
        [HostSetting.ReleaseNotice] = "What's new",
        [HostSetting.RecoveryNotice] = "recovery acknowledgment"
    };
}
