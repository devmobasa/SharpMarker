using SharpMarker.Config;
using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Diagnostics;

/// <summary>The report's sections, in the order the text and Settings list them.</summary>
public enum DoctorSectionId
{
    CommandsReceived, Performance, Build, Desktop, Wayland, Portals, Tools, Background, HyprlandKeys, Files, Language
}

/// <summary>The labels of the report's fixed rows. Protocol, portal and tool rows are labelled with their own names.</summary>
public enum DoctorLabel
{
    Version, Commit, RuntimeIdentifier, NativeAot, Runtime, Executable, CurrentDesktop, SessionType, WaylandDisplay, Compositor, Registry,
    PortalService, TrayHost, Daemon, ServiceFile, ServiceEnabled, ServiceActive, DesktopEntry, InterfaceLanguage, LanguageSetting, LanguageOverride,
    ToggleShortcut, ChineseFont, Hyprland, TakenKeys, FrameNow, FrameMean, FramePeak, FrameBudget, ProcessReady, HideShown, FrameActivity,
    PerformanceUnavailable
}

/// <summary>How a row reads at a glance: fine, worth a look, missing something Wayscriber needs, or only information.</summary>
public enum DoctorStatus
{
    Ok, Warning, Missing, Info
}

/// <summary>
/// The report's words. The command line and Copy debug info always use English, so a pasted report reads the same to everyone; Settings
/// shows the selected language.
/// </summary>
public abstract class DoctorText
{
    public abstract string UnfinishedRecording { get; }

    public abstract string RecordingFacts { get; }

    public abstract string CommandRefusal( ReceivedCommandRefusal refusal );

    public abstract string HealthSummary( int count );

    public abstract string CommandHistoryState( ReceivedCommandsState state );

    public abstract string CommandSource( ReceivedCommandSource source );

    public abstract string CommandResult( string? refusal );

    public abstract string Heading { get; }

    public abstract IReadOnlyDictionary<DoctorSectionId, string> Sections { get; }

    public abstract IReadOnlyDictionary<DoctorLabel, string> Labels { get; }

    /// <summary>The short words the text report puts before each row.</summary>
    public abstract IReadOnlyDictionary<DoctorStatus, string> Statuses { get; }

    public abstract IReadOnlyDictionary<DoctorFeature, string> Features { get; }

    public abstract IReadOnlyDictionary<DoctorPathId, string> Paths { get; }

    public abstract IReadOnlyDictionary<SetupFileState, string> FileStates { get; }

    public abstract string Yes { get; }

    public abstract string No { get; }

    public abstract string NotSet { get; }

    public abstract string Unknown { get; }

    public abstract string Missing { get; }

    public abstract string ShortcutUnassigned { get; }

    public abstract string ShortcutAssignment { get; }

    public abstract string CommitUnavailable { get; }

    public abstract string WaylandUnset { get; }

    public abstract string BusUnset { get; }

    public abstract string TrayHostPresent { get; }

    public abstract string TrayHostMissing { get; }

    public abstract string NotRunning { get; }

    public abstract string NotCreated { get; }

    public abstract string Folder { get; }

    public abstract string NoChineseFont { get; }

    public abstract string Required { get; }

    public abstract string OverlayNeedsOne { get; }

    public abstract string NotHyprland { get; }

    public abstract string NoTakenKeys { get; }

    public abstract string RunsSharpMarker { get; }

    /// <summary>Joins feature names and other short items in one line.</summary>
    public abstract string ListSeparator { get; }

    /// <summary>Joins a row's value or detail parts, such as a size and a modified time.</summary>
    public abstract string PartSeparator { get; }

    public abstract string Generated( string time );

    public abstract string ProtocolVersion( uint version );

    public abstract string Failed( string detail );

    public abstract string Running( int? processId, string? uptime );

    public abstract string Hours( long hours, long minutes );

    public abstract string Minutes( long minutes );

    public abstract string Seconds( long seconds );

    public abstract string Size( string amount, DoctorSizeUnit unit );

    public abstract string Modified( string time );

    public abstract string Languages( string list );

    public abstract string MissingLanguages( string list );

    public abstract string MissingEncoders( string list );

    public abstract string Compositor( DoctorCompositorKind kind, string? version );

    /// <summary>The label of the command with the stable id <paramref name="command"/>, or the id itself for a command this build does not know.</summary>
    public abstract string CommandLabel( string command );

    /// <summary>The label <paramref name="commands"/> gives the command, or the text itself when it names no command of this build.</summary>
    protected static string Label( CommandText commands, string command )
    {
        ArgumentNullException.ThrowIfNull( commands );

        if ( CommandId.TryParse( command, out var id ) && commands.Entries.TryGetValue( id, out var caption ) )
        {
            return caption.Label;
        }

        return command;
    }
}

public enum DoctorSizeUnit
{
    Bytes, KiB, MiB
}

public enum ReceivedCommandRefusal
{
    UnknownCommand, Stopping, QueueFull, ShortcutExpired, Hidden, ValueRefused, CallerLeft
}
