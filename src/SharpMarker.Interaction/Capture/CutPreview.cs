using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Capture;

/// <summary>
/// The preview of a review's cuts: none while nothing is cut, preparing while a worker joins the strips the cuts keep, ready with the joined
/// image, or failed when that work failed or timed out. Failed lasts until a cut changes: meanwhile delivery and new cuts are refused, as
/// they were while nothing named the state. <see cref="After"/> is its only transition and <c>ReviewSurface.ChangePreview</c> its only
/// writer. A result or a timeout for other work than the one preparing is stale and ignored, and so is any other pair; none throws.
/// </summary>
internal abstract record CutPreview
{
    internal static readonly CutPreview None = new Uncut( );

    internal static readonly CutPreview Failed = new Failure( );

    /// <summary>Whether delivery and a new cut may use what the review shows: nothing is cut, or the cut image is ready.</summary>
    internal bool Usable => this is Uncut or Ready;

    /// <summary>Whether <paramref name="work"/> is the work this preview waits for.</summary>
    internal bool Awaits( OperationId work ) => this is Preparing preparing && preparing.Work == work;

    internal CutPreview After( CutPreviewEvent change ) => (this, change.Kind) switch
    {
        (_, CutPreviewChange.Cleared ) => None,
        (_, CutPreviewChange.Started ) => new Preparing( change.Work ),
        (Preparing preparing, CutPreviewChange.Prepared ) when preparing.Work == change.Work => change.Image is { } image ? new Ready( image ) : Failed,
        (Preparing preparing, CutPreviewChange.TimedOut ) when preparing.Work == change.Work => Failed,
        _ => this
    };

    internal sealed record Uncut : CutPreview;

    internal sealed record Preparing( OperationId Work ) : CutPreview;

    internal sealed record Ready( ReviewImage Image ) : CutPreview;

    internal sealed record Failure : CutPreview;
}

internal enum CutPreviewChange
{
    Cleared,
    Started,
    Prepared,
    TimedOut
}

/// <summary>One event for <see cref="CutPreview.After"/>: the cuts cleared, work started for them, its result (no image if it failed) or its timeout.</summary>
internal readonly record struct CutPreviewEvent( CutPreviewChange Kind, OperationId Work = default, ReviewImage? Image = null )
{
    internal static readonly CutPreviewEvent Cleared = new( CutPreviewChange.Cleared );

    internal static CutPreviewEvent Started( OperationId work ) => new( CutPreviewChange.Started, work );

    internal static CutPreviewEvent Prepared( OperationId work, ReviewImage? image ) => new( CutPreviewChange.Prepared, work, image );

    internal static CutPreviewEvent TimedOut( OperationId work ) => new( CutPreviewChange.TimedOut, work );
}
