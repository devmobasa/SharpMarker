using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;

namespace SharpMarker.Configurator;

public abstract partial class BackgroundText
{
    public abstract IReadOnlyDictionary<SetupFileState, string> FileStates { get; }

    public abstract IReadOnlyDictionary<SetupResultKind, string> Results { get; }

    public abstract IReadOnlyDictionary<SetupFailureKind, string> Failures { get; }

    public abstract IReadOnlyDictionary<ProcessFailure, string> ProcessFailures { get; }

    public abstract IReadOnlyDictionary<string, string> ServiceStates { get; }

    public string Result( SetupResult result ) => string.Format( CultureInfo.InvariantCulture, Results[result.Kind], result.Path );

    public string Failure( SetupIssue issue )
    {
        var outcome = issue.Failure is { } failure ? ProcessFailures[failure] : issue.ExitCode.ToString( CultureInfo.InvariantCulture );

        return string.Format( CultureInfo.InvariantCulture, Failures[issue.Kind], issue.Path, issue.Action, outcome, issue.Detail );
    }

    public string ServiceState( string state ) => ServiceStates.TryGetValue( state, out var caption ) ? caption : state;
}

public sealed partial class EnglishBackgroundText : BackgroundText
{
    public override IReadOnlyDictionary<SetupFileState, string> FileStates { get; }

    public override IReadOnlyDictionary<SetupResultKind, string> Results { get; }

    public override IReadOnlyDictionary<SetupFailureKind, string> Failures { get; }

    public override IReadOnlyDictionary<ProcessFailure, string> ProcessFailures { get; }

    public override IReadOnlyDictionary<string, string> ServiceStates { get; }

    private static readonly IReadOnlyDictionary<SetupFileState, string> FileCaptions = new Dictionary<SetupFileState, string>
    {
        [SetupFileState.UndoPending] = "missing (undo pending)",
        [SetupFileState.NotInstalled] = "not installed",
        [SetupFileState.Unmanaged] = "existing (not managed by setup)",
        [SetupFileState.Installed] = "installed",
        [SetupFileState.Changed] = "changed (backup retained)"
    };

    private static readonly IReadOnlyDictionary<SetupResultKind, string> ResultCaptions = new Dictionary<SetupResultKind, string>
    {
        [SetupResultKind.ServiceStarted] = "Service installed, enabled and started.",
        [SetupResultKind.Installed] = "Installed: {0}",
        [SetupResultKind.AlreadyRemoved] = "Already removed: {0}",
        [SetupResultKind.RemovedRestored] = "Removed and restored previous setup: {0}"
    };

    private static readonly IReadOnlyDictionary<SetupFailureKind, string> FailureCaptions = new Dictionary<SetupFailureKind, string>
    {
        [SetupFailureKind.Masked] = "The service is masked. Unmask it explicitly before installing.",
        [SetupFailureKind.UnownedFile] = "No setup backup exists; refusing to remove an unowned file: {0}",
        [SetupFailureKind.UnmanagedService] = "The existing service is not managed by Wayscriber. Resolve it explicitly before installing; " +
            "its file and enablement links were left unchanged.",
        [SetupFailureKind.NotRestorable] =
            "Service state cannot be restored automatically. Leave it disabled and stopped before setup; backups are retained.",
        [SetupFailureKind.InvalidSavedState] = "Invalid saved service state; backup retained.",
        [SetupFailureKind.ProcessFailed] =
            "systemctl --user {1} failed ({2}): {3} Setup may be partial; backups are retained. Correct the error and repeat the action.",
        [SetupFailureKind.ChangedTemplates] = "Remove the existing setup before installing changed integration files. Backup retained: {0}",
        [SetupFailureKind.ChangedFile] = "The installed file changed; refusing to overwrite it. Backup retained: {0}",
        [SetupFailureKind.UnexpectedBackupContents] = "Unfamiliar backup contents; refusing to change setup: {0}",
        [SetupFailureKind.IncompleteBackup] = "Incomplete setup backup: {0}",
        [SetupFailureKind.ControlCharacters] = "Integration paths must not contain control characters.",
        [SetupFailureKind.UnsafePath] = "Integration paths must not traverse symbolic links: {0}",
        [SetupFailureKind.NotRegularFile] = "Expected a regular integration file: {0}"
    };

    private static readonly IReadOnlyDictionary<ProcessFailure, string> ProcessCaptions = new Dictionary<ProcessFailure, string>
    {
        [ProcessFailure.Start] = "Start",
        [ProcessFailure.Timeout] = "Timeout",
        [ProcessFailure.Canceled] = "Canceled",
        [ProcessFailure.OutputLimit] = "OutputLimit",
        [ProcessFailure.Input] = "Input"
    };

    private static readonly IReadOnlyDictionary<string, string> ServiceCaptions = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["not-found"] = "not-found",
        ["active"] = "active",
        ["inactive"] = "inactive",
        ["failed"] = "failed",
        ["activating"] = "activating",
        ["deactivating"] = "deactivating",
        ["reloading"] = "reloading",
        ["enabled"] = "enabled",
        ["enabled-runtime"] = "enabled-runtime",
        ["disabled"] = "disabled",
        ["static"] = "static",
        ["masked"] = "masked",
        ["masked-runtime"] = "masked-runtime",
        ["indirect"] = "indirect",
        ["linked"] = "linked",
        ["linked-runtime"] = "linked-runtime",
        ["alias"] = "alias",
        ["generated"] = "generated",
        ["transient"] = "transient",
        ["bad"] = "bad"
    };
}
