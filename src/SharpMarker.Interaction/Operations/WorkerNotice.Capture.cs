using SharpMarker.Interaction.Localization;
namespace SharpMarker.Interaction.Operations;

public sealed record CaptureSavedNotice( string? File ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.CaptureSaved( File );
}

public sealed record CopiedRegionNotice( int Width, int Height ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.CopiedRegion( Width, Height );
}

public sealed record ScreenshotSaveFailedNotice( string Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.ScreenshotSaveFailed( Error );
}

public sealed record PdfSaveFailedNotice( string Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.PdfSaveFailed( Error );
}

public sealed record ScreenshotDurabilityUnconfirmedNotice( string Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.ScreenshotDurabilityUnconfirmed( Error );
}

public sealed record PdfDurabilityUnconfirmedNotice( string Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.PdfDurabilityUnconfirmed( Error );
}

public sealed record FreezeVerificationFailedNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.FreezeVerificationFailed( Reason.Format( text ) );
}

public sealed record PdfRenderFailedNotice( string Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.PdfRenderFailed( Error );
}

public sealed record SvgRenderFailedNotice( string Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.SvgRenderFailed( Error );
}

public sealed record RecordingFailedNotice( string Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.RecordingFailed( Error );
}

public sealed record ReplayEncodeFailedNotice( string Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.ReplayEncodeFailed( Error );
}

public sealed record SvgFilesSavedNotice( int Count ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.SvgFilesSaved( Count );
}

/// <summary>
/// A numbered SVG export that stopped part way: why it stopped, and the full paths of the pages it had saved, which stay where they are.
/// </summary>
public sealed record SvgPagesKeptNotice( IReadOnlyList<string> Pages, WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.SvgPagesKept( Reason.Format( text ), Path.GetDirectoryName( Pages[0] ) ?? "",
        string.Join( ", ", Pages.Select( Path.GetFileName ) ) );
}

public sealed record SceneExportFailedNotice( string Name, WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.SceneExportFailed( Name, Reason.Format( text ) );
}

public sealed record BufferResolutionFallbackNotice( WorkerNotice Message ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.BufferResolutionFallback( Message.Format( text ) );
}

public sealed record CaptureNeedsDirectNotice( WorkerNotice Message ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.CaptureNeedsDirect( Message.Format( text ) );
}

public sealed record CaptureDeliveredNotice( WorkerNotice? File, bool ClipboardRequested, bool Copied ) : WorkerNotice
{
    public WorkerNotice? ClipboardFailure { get; init; }

    public override string Format( UiText text )
    {
        if ( ClipboardFailure is { } failure )
        {
            var helper = failure.Format( text );

            return File is null ? helper : text.Workers.SavedAndCopyFailed( File.Format( text ) ) + " · " + helper;
        }

        if ( File is null )
        {
            var kind = Copied ? WorkerNoticeId.ScreenshotCopied : WorkerNoticeId.ScreenshotCopyFailed;

            return text.Workers.Messages[kind];
        }

        var file = File.Format( text );
        if ( !ClipboardRequested )
        {
            return file;
        }

        return Copied ? text.Workers.SavedAndCopied( file ) : text.Workers.SavedAndCopyFailed( file );
    }
}

public sealed record MarkdownExportNotice( MarkdownExportTextKey Key, string Detail ) : WorkerNotice
{
    public override string Format( UiText text ) => string.Format( text.CommandPanel.MarkdownExport[Key], Detail );
}
