using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Integration;

namespace SharpMarker.App;

/// <summary>
/// The report's invariant English for <c>--doctor</c>, as all command-line output is. Settings and the overlay use the selected
/// <see cref="DoctorText"/> catalogue instead; a test keeps this wording equal to the English catalogue.
/// </summary>
internal sealed partial class InvariantDoctorText : DoctorText
{
    public override string UnfinishedRecording => "Unfinished recording";

    public override string RecordingFacts => "{0} · {1:0} min · {2:0.#} MB";

    public override string ShortcutUnassigned => "registered, no key assigned";

    public override string ShortcutAssignment => "Assign Show or hide overlay in the desktop's global shortcut settings.";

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

    internal InvariantDoctorText( )
    {
        Heading = "Wayscriber diagnostics";
        Sections = SectionCaptions.ToFrozenDictionary( );
        Labels = LabelCaptions.ToFrozenDictionary( );
        Statuses = StatusCaptions.ToFrozenDictionary( );
        Features = FeatureCaptions.ToFrozenDictionary( );
        Paths = PathCaptions.ToFrozenDictionary( );
        FileStates = FileCaptions.ToFrozenDictionary( );
        Yes = "yes";
        No = "no";
        NotSet = "not set";
        Unknown = "unknown";
        Missing = "missing";
        CommitUnavailable = "unavailable";
        WaylandUnset = "No Wayland display: WAYLAND_DISPLAY is not set";
        BusUnset = "No session bus: DBUS_SESSION_BUS_ADDRESS is not set";
        TrayHostPresent = "present";
        TrayHostMissing = "no StatusNotifierWatcher; the tray icon waits for one";
        NotRunning = "not running";
        NotCreated = "not created yet";
        Folder = "folder";
        NoChineseFont = "no installed font draws Chinese";
        Required = "required";
        OverlayNeedsOne = "the overlay needs layer-shell or xdg-shell";
        NotHyprland = "not Hyprland";
        NoTakenKeys = "Hyprland takes none of the overlay's shortcuts first.";
        RunsSharpMarker = "runs Wayscriber";
        ListSeparator = ", ";
        PartSeparator = " · ";
        _generated = "Generated {0}";
        _protocolVersion = "v{0}";
        _failed = "failed: {0}";
        _running = "running, process {0}";
        _runningWithUptime = "running, process {0}, up {1}";
        _hours = "{0} h {1} min";
        _minutes = "{0} min";
        _seconds = "{0} s";
        _modified = "modified {0}";
        _languages = "languages: {0}";
        _missingLanguages = "no language data for {0}";
        _missingEncoders = "no H.264 encoder for MP4 replays ({0})";
        _compositorVersion = "{0} {1}";
        _sizes = SizeCaptions.ToFrozenDictionary( );
        _compositors = CompositorCaptions.ToFrozenDictionary( );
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

    /// <summary>The canonical English label, as <c>--list-commands</c> prints it.</summary>
    public override string CommandLabel( string command ) =>
        CommandSpecifications.All.FirstOrDefault( specification => specification.Id.Value == command )?.Label ?? command;

    private static string Number( long value ) => value.ToString( CultureInfo.InvariantCulture );

    private static string Format( string template, params object[] values ) => string.Format( CultureInfo.InvariantCulture, template, values );
}
