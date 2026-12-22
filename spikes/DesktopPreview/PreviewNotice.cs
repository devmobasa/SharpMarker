using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

/// <summary>A message that waits for the language it is shown in, since the profile that chooses the language may not be read yet.</summary>
internal delegate string PreviewNotice( UiText text );

/// <summary>A failure whose cause the user reads in the chosen language. Its own message stays English, for diagnostics.</summary>
internal class PreviewNoticeException( PreviewNotice notice, Exception? cause = null ) : IOException( notice( UiText.English ), cause )
{
    internal PreviewNotice Notice { get; } = notice;
}

/// <summary>A worker's notice with a text from the host's own catalogue.</summary>
internal sealed record PreviewWorkerNotice( PreviewNotice Notice ) : WorkerNotice
{
    public override string Format( UiText text ) => Notice( text );
}
