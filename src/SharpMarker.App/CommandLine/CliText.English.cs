namespace SharpMarker.App;

internal sealed class EnglishCliText( ) : CliText( new Dictionary<CliCaption, string>
{
    [CliCaption.UsageNext] = "Run wayscriber --help for the available options.",
    [CliCaption.NoDaemon] = "Wayscriber is not running. Run wayscriber --daemon, or set up the service with wayscriber --install-service.",
    [CliCaption.StopUnconfirmed] = "Run wayscriber --doctor to check if the instance is still running.",
    [CliCaption.StopBeforeRetry] = "Run wayscriber --stop before trying again.",
    [CliCaption.SeeDoctor] = "Run wayscriber --doctor for details.",
    [CliCaption.CheckConfiguration] = "Open Settings to inspect the configuration.",
    [CliCaption.SetupNext] = "Run wayscriber --doctor or open Settings › System › Background to inspect setup.",
    [CliCaption.SettingsBackground] = "Daemon mode is disabled. Enable it in Settings › System › Background.",
    [CliCaption.SessionNotFound] = "Session label was not renamed. The file is missing from the recent-session catalogue. " +
                                   "Find its path in Settings › System › Session.",
    [CliCaption.SessionNext] = "Run wayscriber --session-info to inspect the saved session.",
    [CliCaption.UpdateFailed] = "Update check skipped: configuration could not be read.",
    [CliCaption.SessionInfoFailed] = "Could not read the saved session ({0}). Open Settings › System › Session to inspect it."
} );
