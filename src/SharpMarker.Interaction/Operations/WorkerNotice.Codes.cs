using SharpMarker.Interaction.Localization;
namespace SharpMarker.Interaction.Operations;

/// <summary>
/// The service error codes a worker notice can carry, as the worker text captions them. Services map each of their error enums to
/// these keys through a typed table, so renaming an enum member cannot lose its caption.
/// </summary>
public enum WorkerCode
{
    Locked, Conflict, InvalidExisting, MissingAsset, AssetLimit, InvalidDocument, Io, TooLarge, FileSizeCap,
    DiskFull, NotPermitted, FolderMissing,
    DestinationExists, SourceChanged, SavedNotFlushed, SaveFailed, LoadFailed, InvalidName,
    Start, Timeout, Canceled, OutputLimit, Input,
    OutputUnknown, IncompleteGeometry, ViewportNotFullOutput, LayoutAmbiguous, OverlappingOutputs
}

/// <summary>A typed service error code whose display caption belongs to the selected worker text.</summary>
public sealed record WorkerCodeNotice( WorkerCode Code ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.Codes[Code];
}

public sealed record ProcessExitNotice( int Code ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.ProcessExit( Code );
}
