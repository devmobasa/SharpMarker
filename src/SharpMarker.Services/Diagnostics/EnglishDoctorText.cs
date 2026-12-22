using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Diagnostics;

public sealed partial class EnglishDoctorText : DoctorText
{
    public override string UnfinishedRecording => _healthText( "Unfinished recording" );

    public override string RecordingFacts => _healthText( "{0} · {1:0} min · {2:0.#} MB" );

    public override string ShortcutUnassigned => _healthText( "registered, no key assigned" );

    public override string ShortcutAssignment => _healthText( "Assign Show or hide overlay in the desktop's global shortcut settings." );

    private readonly string _generated;

    private readonly string _protocolVersion;

    private readonly string _failed;

    private readonly string _running;

    private readonly string _runningWithUptime;

    private readonly string _hours;

    private readonly string _minutes;

    private readonly string _seconds;

    private readonly string _modified;

    private readonly string _languages;

    private readonly string _missingLanguages;

    private readonly string _missingEncoders;

    private readonly string _compositorVersion;

    private readonly CommandText _commands;

    public EnglishDoctorText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _healthText = transform;
        Heading = transform( "Wayscriber diagnostics" );
        Sections = Translate( SectionCaptions, transform );
        Labels = Translate( LabelCaptions, transform );
        Statuses = Translate( StatusCaptions, transform );
        Features = Translate( FeatureCaptions, transform );
        Paths = Translate( PathCaptions, transform );
        FileStates = Translate( FileCaptions, transform );
        Yes = transform( "yes" );
        No = transform( "no" );
        NotSet = transform( "not set" );
        Unknown = transform( "unknown" );
        Missing = transform( "missing" );
        CommitUnavailable = transform( "unavailable" );
        WaylandUnset = transform( "No Wayland display: WAYLAND_DISPLAY is not set" );
        BusUnset = transform( "No session bus: DBUS_SESSION_BUS_ADDRESS is not set" );
        TrayHostPresent = transform( "present" );
        TrayHostMissing = transform( "no StatusNotifierWatcher; the tray icon waits for one" );
        NotRunning = transform( "not running" );
        NotCreated = transform( "not created yet" );
        Folder = transform( "folder" );
        NoChineseFont = transform( "no installed font draws Chinese" );
        Required = transform( "required" );
        OverlayNeedsOne = transform( "the overlay needs layer-shell or xdg-shell" );
        NotHyprland = transform( "not Hyprland" );
        NoTakenKeys = transform( "Hyprland takes none of the overlay's shortcuts first." );
        RunsSharpMarker = transform( "runs Wayscriber" );
        _commands = new EnglishCommandText( transform );
        ListSeparator = transform( ", " );
        PartSeparator = transform( " · " );
        _generated = transform( "Generated {0}" );
        _protocolVersion = transform( "v{0}" );
        _failed = transform( "failed: {0}" );
        _running = transform( "running, process {0}" );
        _runningWithUptime = transform( "running, process {0}, up {1}" );
        _hours = transform( "{0} h {1} min" );
        _minutes = transform( "{0} min" );
        _seconds = transform( "{0} s" );
        _modified = transform( "modified {0}" );
        _languages = transform( "languages: {0}" );
        _missingLanguages = transform( "no language data for {0}" );
        _missingEncoders = transform( "no H.264 encoder for MP4 replays ({0})" );
        _compositorVersion = transform( "{0} {1}" );
        _sizes = Translate( SizeCaptions, transform );
        _compositors = Translate( CompositorCaptions, transform );
    }

    public override string Heading { get; }

    public override IReadOnlyDictionary<DoctorSectionId, string> Sections { get; }

    public override IReadOnlyDictionary<DoctorLabel, string> Labels { get; }

    public override IReadOnlyDictionary<DoctorStatus, string> Statuses { get; }

    public override IReadOnlyDictionary<DoctorFeature, string> Features { get; }

    public override IReadOnlyDictionary<DoctorPathId, string> Paths { get; }

    public override IReadOnlyDictionary<SetupFileState, string> FileStates { get; }

    public override string Yes { get; }

    public override string No { get; }

    public override string NotSet { get; }

    public override string Unknown { get; }

    public override string Missing { get; }

    public override string CommitUnavailable { get; }

    public override string WaylandUnset { get; }

    public override string BusUnset { get; }

    public override string TrayHostPresent { get; }

    public override string TrayHostMissing { get; }

    public override string NotRunning { get; }

    public override string NotCreated { get; }

    public override string Folder { get; }

    public override string NoChineseFont { get; }

    public override string Required { get; }

    public override string OverlayNeedsOne { get; }

    public override string NotHyprland { get; }

    public override string NoTakenKeys { get; }

    public override string RunsSharpMarker { get; }

    public override string ListSeparator { get; }

    public override string PartSeparator { get; }

    public override string Generated( string time ) => Format( _generated, time );

    public override string ProtocolVersion( uint version ) => Format( _protocolVersion, version.ToString( CultureInfo.InvariantCulture ) );

    public override string Failed( string detail ) => Format( _failed, detail );

    public override string Running( int? processId, string? uptime )
    {
        var process = processId?.ToString( CultureInfo.InvariantCulture ) ?? Unknown;

        return uptime is null ? Format( _running, process ) : Format( _runningWithUptime, process, uptime );
    }

    public override string Hours( long hours, long minutes ) => Format( _hours, Number( hours ), Number( minutes ) );

    public override string Minutes( long minutes ) => Format( _minutes, Number( minutes ) );

    public override string Seconds( long seconds ) => Format( _seconds, Number( seconds ) );

    public override string Size( string amount, DoctorSizeUnit unit ) => Format( _sizes[unit], amount );

    public override string Modified( string time ) => Format( _modified, time );

    public override string Languages( string list ) => Format( _languages, list );

    public override string MissingLanguages( string list ) => Format( _missingLanguages, list );

    public override string MissingEncoders( string list ) => Format( _missingEncoders, list );

    public override string Compositor( DoctorCompositorKind kind, string? version ) =>
        version is null ? _compositors[kind] : Format( _compositorVersion, _compositors[kind], version );

    public override string CommandLabel( string command ) => Label( _commands, command );

    private static string Number( long value ) => value.ToString( CultureInfo.InvariantCulture );

    private static string Format( string template, params object[] values ) => string.Format( CultureInfo.InvariantCulture, template, values );

    private static FrozenDictionary<TKey, string> Translate<TKey>( IReadOnlyDictionary<TKey, string> captions, Func<string, string> transform )
        where TKey : notnull => captions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );
}
