using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// The work an entry point can find in progress and end before it changes what that work is on, such as a page change, a hide or a tool
/// change. <see cref="InteractionRuntime.EndInProgress"/> ends the work it is given in the order of this list, whichever an entry point names.
/// </summary>
[Flags]
internal enum InProgress
{
    None = 0,

    /// <summary>
    /// A style only previewed reverts first, so nothing after it commits a preview: the text it was previewed on keeps its own style, and
    /// that text is still being typed when the preview reverts on it.
    /// </summary>
    StylePreview = 1 << 0,

    /// <summary>A freeform polygon's unfinished draft is discarded.</summary>
    PolygonDraft = 1 << 1,

    /// <summary>An image crop is canceled.</summary>
    ImageCrop = 1 << 2,

    /// <summary>The text being typed is finished, kept unless the entry point says otherwise.</summary>
    Text = 1 << 3,

    /// <summary>The pointer's capture ends without its release, last, once nothing else can still begin a gesture.</summary>
    Capture = 1 << 4,

    All = StylePreview | PolygonDraft | ImageCrop | Text | Capture
}

internal sealed partial class InteractionRuntime
{
    /// <summary>
    /// Ends the work in progress an entry point names, in the one order <see cref="InProgress"/> lists, and returns what that did. Each entry
    /// point names only the work it ends; what it does besides, such as stopping a playback or closing surfaces, stays with it.
    /// </summary>
    /// <param name="reason">Why the pointer's capture ends, for the surface that held it.</param>
    /// <param name="keepText">The text being typed is kept rather than discarded.</param>
    /// <param name="exitText">Finishing new text leaves text input for the Pen, as Escape does.</param>
    internal Outcome EndInProgress( InProgress work, string reason, bool keepText = true, bool exitText = false )
    {
        if ( work.HasFlag( InProgress.StylePreview ) )
        {
            Styles.Active?.Cancel( );
        }

        if ( work.HasFlag( InProgress.PolygonDraft ) )
        {
            Canvas.CancelPolygonDraft( );
        }

        var result = work.HasFlag( InProgress.ImageCrop ) ? FinishImageCrop( false ) : Outcome.Ignored;
        if ( work.HasFlag( InProgress.Text ) )
        {
            result = result.Combine( Text.FinishText( keepText, exitText ) );
        }

        return work.HasFlag( InProgress.Capture ) ? result.Combine( Router.CancelCapture( reason ) ) : result;
    }
}
