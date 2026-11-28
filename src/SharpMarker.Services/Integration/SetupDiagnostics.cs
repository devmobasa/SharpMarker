using System.Globalization;

namespace SharpMarker.Services.Integration;

/// <summary>Invariant setup diagnostics for CLI output and exception messages; windows receive the structured results.</summary>
public static class SetupDiagnostics
{
    public static string FormatInvariant( SetupResult result ) => result.Kind switch
    {
        SetupResultKind.Status => StatusInvariant( result ),
        SetupResultKind.ServiceStarted => "Service installed, enabled and started.",
        SetupResultKind.Installed => "Installed: " + result.Path,
        SetupResultKind.AlreadyRemoved => "Already removed: " + result.Path,
        SetupResultKind.RemovedRestored => "Removed and restored previous setup: " + result.Path,
        _ => throw new ArgumentOutOfRangeException( nameof( result ) )
    };

    public static string FileStateInvariant( SetupFileState state ) => state switch
    {
        SetupFileState.UndoPending => "missing (undo pending)",
        SetupFileState.NotInstalled => "not installed",
        SetupFileState.Unmanaged => "existing (not managed by setup)",
        SetupFileState.Installed => "installed",
        SetupFileState.Changed => "changed (backup retained)",
        _ => throw new ArgumentOutOfRangeException( nameof( state ) )
    };

    public static string FormatInvariant( SetupIssue issue ) => issue.Kind switch
    {
        SetupFailureKind.Masked => "The service is masked. Unmask it explicitly before installing.",
        SetupFailureKind.UnownedFile => "No setup backup exists; refusing to remove an unowned file: " + issue.Path,
        SetupFailureKind.UnmanagedService => "The existing service is not managed by Wayscriber. Resolve it explicitly before installing; " +
            "its file and enablement links were left unchanged.",
        SetupFailureKind.NotRestorable =>
            "Service state cannot be restored automatically. Leave it disabled and stopped before setup; backups are retained.",
        SetupFailureKind.InvalidSavedState => "Invalid saved service state; backup retained.",
        SetupFailureKind.ProcessFailed => ProcessFailureInvariant( issue ),
        SetupFailureKind.ChangedTemplates => "Remove the existing setup before installing changed integration files. Backup retained: " + issue.Path,
        SetupFailureKind.ChangedFile => "The installed file changed; refusing to overwrite it. Backup retained: " + issue.Path,
        SetupFailureKind.UnexpectedBackupContents => "Unfamiliar backup contents; refusing to change setup: " + issue.Path,
        SetupFailureKind.IncompleteBackup => "Incomplete setup backup: " + issue.Path,
        SetupFailureKind.ControlCharacters => "Integration paths must not contain control characters.",
        SetupFailureKind.UnsafePath => "Integration paths must not traverse symbolic links: " + issue.Path,
        SetupFailureKind.NotRegularFile => "Expected a regular integration file: " + issue.Path,
        _ => throw new ArgumentOutOfRangeException( nameof( issue ) )
    };

    private static string StatusInvariant( SetupResult result ) =>
        $"Service file: {FileStateInvariant( result.ServiceFile )}\nService enabled: {result.Service!.Enabled}\nService active: {result.Service.Active}\n" +
        $"Desktop entry: {FileStateInvariant( result.DesktopFile )}";

    private static string ProcessFailureInvariant( SetupIssue issue ) =>
        string.Format( CultureInfo.InvariantCulture,
            "systemctl --user {0} failed ({1}): {2} Setup may be partial; backups are retained. Correct the error and repeat the action.",
            issue.Action, issue.Failure?.ToString( ) ?? issue.ExitCode.ToString( CultureInfo.InvariantCulture ), issue.Detail );
}
