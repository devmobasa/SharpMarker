using System.Collections.Immutable;
using Wayscriber.Services.Integration;

namespace Wayscriber.Services.Diagnostics;

/// <summary>
/// What <c>wayscriber --doctor</c> found, as one value. The command line prints it as text or JSON, Settings › Diagnostics shows it in
/// cards, and Copy debug info copies its text. It reports; nothing in it decides whether Wayscriber may run.
/// </summary>
public sealed record DoctorReport(
    int Schema,
    DateTimeOffset Generated,
    DoctorBuild Build,
    DoctorDesktop Desktop,
    DoctorWayland Wayland,
    DoctorPortals Portals,
    ImmutableArray<DoctorTool> Tools,
    DoctorBackground Background,
    DoctorHyprlandKeys HyprlandKeys,
    ImmutableArray<DoctorPath> Paths,
    DoctorLanguage Language )
{
    /// <summary>Additive daemon receipts; old schema-1 reports without this field remain readable.</summary>
    public ReceivedCommandsReport CommandsReceived { get; init; } = new( ReceivedCommandsState.Unsupported, [] );

    public FramePerformance Performance { get; init; } = FramePerformance.Unsupported;

    public ImmutableArray<Recording.RecordingTakeInfo> UnfinishedRecordings { get; init; } = [];

    /// <summary>The JSON shape's version; a reader refuses any other.</summary>
    public const int CurrentSchema = 1;
}

/// <param name="Executable">The executable that wrote the report, with the home directory shown as <c>~</c>.</param>
public sealed record DoctorBuild( string Version, string? Commit, string RuntimeIdentifier, bool NativeAot, string Runtime, string? Executable );

/// <param name="Compositor">The compositor the environment names, when Wayscriber knows how to ask it for its version.</param>
public sealed record DoctorDesktop( string? CurrentDesktop, string? SessionType, string? WaylandDisplay, DoctorCompositor? Compositor );

/// <param name="Version">The version the compositor reports, or null when it did not answer in time.</param>
public sealed record DoctorCompositor( DoctorCompositorKind Kind, string? Version );

/// <summary>Whether a connection the report needed was made.</summary>
public enum DoctorReach
{
    /// <summary>Connected, and the answers below are what it said.</summary>
    Reached,

    /// <summary>The environment names no display or bus to connect to.</summary>
    Unset,

    /// <summary>The connection or the question failed; the detail says how.</summary>
    Failed
}

public enum DoctorCompositorKind
{
    Hyprland, Sway
}

/// <param name="Protocols">Every global Wayscriber binds, present or not; empty when the registry was not reached.</param>
public sealed record DoctorWayland( DoctorReach Reach, string? Detail, ImmutableArray<DoctorProtocol> Protocols );

/// <param name="Version">The version the compositor advertises, or null when the global is missing.</param>
public sealed record DoctorProtocol( string Interface, uint? Version, DoctorNeed Need, ImmutableArray<DoctorFeature> Features );

/// <summary>How much Wayscriber depends on a protocol, portal or tool.</summary>
public enum DoctorNeed
{
    /// <summary>The overlay cannot start without it.</summary>
    Required,

    /// <summary>The overlay needs this one or another of its kind, such as layer-shell or xdg-shell.</summary>
    Alternative,

    /// <summary>Only the features it lists stop working without it.</summary>
    Optional
}

/// <summary>What a protocol, portal or tool makes possible.</summary>
public enum DoctorFeature
{
    Overlay, OverlayFallback, Buffers, Monitors, MonitorGeometry, Input, Activation, CursorShapes, InputMethods, FractionalScaling, FrameTiming,
    ScreenCapture, Tablet, PortalScreenshots, ColorPicker, FileDialogs, OpenFolders, GlobalShortcuts, CopyTextFromScreen, Clipboard,
    ReplayExport, PdfImport, ScreenRecording, TouchpadPinch, ScrollPassthrough, DesktopNotifications
}

/// <param name="Interfaces">The portal interfaces Wayscriber calls; empty when the bus was not reached.</param>
public sealed record DoctorPortals( DoctorReach Reach, string? Detail, ImmutableArray<DoctorPortal> Interfaces );

/// <param name="Version">The interface's <c>version</c> property, or null when the portal does not offer the interface.</param>
public sealed record DoctorPortal( string Interface, uint? Version, ImmutableArray<DoctorFeature> Features );

/// <param name="Version">The first line the tool prints for its version, or null when it is missing or did not answer.</param>
/// <param name="Languages">Tesseract's installed language data; empty for other tools.</param>
/// <param name="MissingLanguages">The configured OCR languages that have no installed data.</param>
/// <param name="Detail">Why the tool could not be asked, such as a timeout.</param>
public sealed record DoctorTool(
    string Name,
    DoctorToolState State,
    string? Version,
    ImmutableArray<string> Languages,
    ImmutableArray<string> MissingLanguages,
    ImmutableArray<DoctorFeature> Features,
    string? Detail )
{
    /// <summary>The H.264 encoders Wayscriber asks ffmpeg for, when it has none of them; empty for other tools.</summary>
    public ImmutableArray<string> MissingEncoders { get; init; } = [];
}

public enum DoctorToolState
{
    Found, Missing, Failed
}

/// <summary>The tray host, the daemon of this profile, and the user service and desktop entry Settings › Background installs.</summary>
public sealed record DoctorBackground( DoctorTray Tray, DoctorDaemon Daemon, DoctorService Service );

/// <param name="HostPresent">Whether a StatusNotifierWatcher owns its bus name; null when the bus was not reached.</param>
public sealed record DoctorTray( DoctorReach Reach, bool? HostPresent, string? Detail );

/// <param name="UptimeSeconds">How long the daemon's process has run, when its process could be found.</param>
public sealed record DoctorDaemon( bool Running, int? ProcessId, long? UptimeSeconds );

/// <param name="Enabled">systemd's enablement state, such as <c>enabled</c>, or null when systemd did not answer.</param>
/// <param name="Active">systemd's activity state, such as <c>active</c>, or null when systemd did not answer.</param>
public sealed record DoctorService( SetupFileState UnitFile, SetupFileState DesktopEntry, string? Enabled, string? Active, string? Detail );

/// <summary>The overlay shortcuts Hyprland takes before the overlay sees them, read from its binds with the effective configuration.</summary>
/// <param name="Detail">Why the binds could not be read.</param>
public sealed record DoctorHyprlandKeys( DoctorHyprlandState State, string? Detail, ImmutableArray<DoctorTakenKey> Keys );

public enum DoctorHyprlandState
{
    NotHyprland, Read, Unavailable
}

/// <param name="Command">The command's stable id, such as <c>app.toggle-help</c>; each reader shows its own label for it.</param>
/// <param name="Chord">The shortcut as people read it, such as <c>Ctrl+Mouse Back</c>.</param>
/// <param name="Bind">What the Hyprland bind does: its description, otherwise its dispatcher and argument.</param>
/// <param name="Yours">The bind runs Wayscriber itself, so it is information, not a conflict.</param>
public sealed record DoctorTakenKey( string Command, string Chord, string Bind, bool Yours );

/// <param name="Path">The path with the home directory shown as <c>~</c>.</param>
/// <param name="Bytes">A file's size; null for a folder or a missing path.</param>
public sealed record DoctorPath( DoctorPathId Id, string Path, bool Exists, bool Folder, long? Bytes, DateTimeOffset? Modified );

/// <summary>The files and folders Wayscriber owns, in the order the report lists them.</summary>
public enum DoctorPathId
{
    Config, Styles, Ui, Session, Sessions, SessionsFolder, Onboarding, StateFolder, Log, UpdateCheck, ServiceUnit, DesktopEntry
}

/// <param name="Code">The interface language in use.</param>
/// <param name="Setting">The configured <c>ui.language</c>.</param>
/// <param name="Override">The <c>WAYSCRIBER_LANGUAGE</c> value when it is set.</param>
/// <param name="ChineseFont">The font that draws Chinese, or null when none covers the probe characters.</param>
public sealed record DoctorLanguage( string Code, string Setting, string? Override, string? ChineseFont );
