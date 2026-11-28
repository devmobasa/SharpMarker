using SharpMarker.Interaction.Localization;
namespace SharpMarker.Interaction.Operations;

/// <summary>What happened when a saved file was to go on the clipboard as well.</summary>
public enum ClipboardFileResult
{
    Copied,

    /// <summary>Something else was copied while the file was being made, so the clipboard kept it.</summary>
    LeftAlone,

    Failed,
    HelperMissing
}

/// <summary>A replay saved and, as asked, copied: the file is saved whatever happened to the copy.</summary>
public sealed record ReplayCopiedNotice( string File, ClipboardFileResult Result ) : WorkerNotice
{
    public override string Format( UiText text ) => Result switch
    {
        ClipboardFileResult.Copied => text.Workers.ReplayCopied( File ),
        ClipboardFileResult.LeftAlone => text.Workers.ReplayCopyLeftAlone( File ),
        ClipboardFileResult.HelperMissing => text.Workers.ReplayCopyFailed( File ) + " · " + text.Workers.Messages[WorkerNoticeId.ClipboardHelperMissing],
        _ => text.Workers.ReplayCopyFailed( File )
    };
}
