using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Integration;

public enum SetupResultKind
{
    Status, ServiceStarted, Installed, AlreadyRemoved, RemovedRestored
}

public enum SetupFileState
{
    NotInstalled, UndoPending, Unmanaged, Installed, Changed
}

/// <summary>Integration outcome and verbatim arguments, formatted by its receiving CLI or window.</summary>
public sealed record SetupResult( SetupResultKind Kind, string? Path = null )
{
    public SetupFileState ServiceFile { get; init; }

    public SetupFileState DesktopFile { get; init; }

    public ServiceState? Service { get; init; }
}

public enum SetupFailureKind
{
    Masked, UnownedFile, UnmanagedService, NotRestorable, InvalidSavedState,
    ProcessFailed, ChangedTemplates, ChangedFile, UnexpectedBackupContents, IncompleteBackup,
    ControlCharacters, UnsafePath, NotRegularFile
}

/// <summary>A setup refusal or process failure; external paths and stderr remain verbatim.</summary>
public sealed record SetupIssue( SetupFailureKind Kind, string? Path = null )
{
    public string? Action { get; init; }

    public ProcessFailure? Failure { get; init; }

    public int ExitCode { get; init; }

    public string? Detail { get; init; }
}

public sealed class SetupException( SetupIssue issue ) : IOException( SetupDiagnostics.FormatInvariant( issue ) )
{
    public SetupIssue Issue { get; } = issue;
}
