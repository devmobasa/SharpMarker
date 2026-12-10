using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Services;

namespace SharpMarker.App;

internal enum CliCaption
{
    Help, HelpNext, UsageNext, UnknownOption, UnknownCommand, Suggestion, NoDaemon, StopUnconfirmed, StopBeforeRetry, ActiveOnlyControl, StoppingControl,
    ProfileInUse, ReleaseProfileBeforeRetry, LaunchOverridesRunning,
    SeeDoctor, CheckConfiguration, SetupNext, SettingsBackground, SessionNotFound, SessionNext, UpdateFailed, JsonRequiresCommand, SessionInfoFailed,
    ConfigPath, StatePath, LogPath, SocketPath, DaemonPid, PidUnavailable, PidStopped, NoLog, InvalidLogLines, LogOptions, ConfigCheckOptions,
    CompletionOptions, InvalidShell, ConfigExists, ConfigMissing, ConfigSource, ConfigDefaults, ConfigIssue, ConfigSourceAbove, ConfigNoValue, ConfigNext,
    ConfigBinding, ConfigUnknownCommand, ConfigCollision, ConfigInvalidBinding, ConfigNoBinding, ConfigFontKept,
    KeymapOptions, KeymapReadFailed, KeymapRow, KeymapDefault, KeymapConfigured, KeymapConflicts, KeymapProblems,
    KeymapTextEditing, KeymapShapeDrag, KeymapOutsideShapeDrag, KeymapSelectTool, KeymapSelection, KeymapCanvas, KeymapCanvasConflict,
    CaptureOptions, NoCaptures, CaptureRow, CaptureDrawings, CaptureClean, CaptureSourceUnknown,
    QuestionOptions,
    QuestionCrop,
    QuestionTimeout,
    QuestionWaiting,
    QuestionSaved,
    QuestionCancelled,
    QuestionTimedOut,
    QuestionControlDisabled,
    QuestionBusy,
    QuestionSaveFailed,
    QuestionUnavailable,
    KeymapCheckSelectedConfiguration, RemoteOptions, RemoteValue, RemoteOrigin, RemoteDone, RemoteInvalid, RemoteUnavailable, StatusOptions,
    StatusShown, StatusHidden, StatusOverview, StatusTool, StatusCanvas, StatusSession, StatusProcess, StatusCapabilities, StatusYes, StatusNo
}

internal abstract class CliText( IReadOnlyDictionary<CliCaption, string> captions )
{
    internal static CliText For( string? language ) => ApplicationLanguages.Shipped
        .ForLaunch( language )
        .Resolve( UiLanguageNames.Automatic ).Text.Cli;

    internal IReadOnlyDictionary<CliCaption, string> Captions { get; } = captions;

    internal string ControlRefusal( DaemonControlRefusal refusal ) =>
        Captions[refusal == DaemonControlRefusal.ActiveOnly ? CliCaption.ActiveOnlyControl : CliCaption.StoppingControl];

    internal string Format( CliCaption caption, params object?[] arguments ) =>
        string.Format( CultureInfo.InvariantCulture, Captions[caption], arguments );
}
