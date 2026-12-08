using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.App;

internal enum CliCaption
{
    Help, HelpNext, UsageNext, UnknownOption, UnknownCommand, Suggestion, NoDaemon, StopUnconfirmed, StopBeforeRetry,
    SeeDoctor, CheckConfiguration, SetupNext, SettingsBackground, SessionNotFound, SessionNext, UpdateFailed, JsonRequiresCommand, SessionInfoFailed,
    ConfigPath, StatePath, LogPath, SocketPath, DaemonPid, PidUnavailable, PidStopped, NoLog, InvalidLogLines, LogOptions, ConfigCheckOptions,
    CompletionOptions, InvalidShell, ConfigExists, ConfigMissing, ConfigSource, ConfigDefaults, ConfigIssue, ConfigSourceAbove, ConfigNoValue, ConfigNext,
    ConfigBinding, ConfigUnknownCommand, ConfigCollision, ConfigInvalidBinding, ConfigNoBinding, ConfigFontKept
}

internal abstract class CliText( IReadOnlyDictionary<CliCaption, string> captions )
{
    internal static CliText For( string? language ) => ApplicationLanguages.Shipped
        .ForLaunch( language )
        .Resolve( UiLanguageNames.Automatic ).Text.Cli;

    internal IReadOnlyDictionary<CliCaption, string> Captions { get; } = captions;

    internal string Format( CliCaption caption, params object?[] arguments ) =>
        string.Format( CultureInfo.InvariantCulture, Captions[caption], arguments );
}
