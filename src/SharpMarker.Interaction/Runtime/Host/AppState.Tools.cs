using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>The tool choices kept beside the session, which none of a session's files records; each change counts in the tools revision.</summary>
public sealed partial class AppState
{
    private EraserMode _eraserMode;

    public EraserMode EraserMode
    {
        get => _eraserMode;
        internal set => Change( ref _eraserMode, value, ref _toolsRevision );
    }

    private EraserShape _eraserShape;

    /// <summary>The pixel eraser's brush, round or Wayscriber's rectangle; like the mode, it is not saved with a session.</summary>
    public EraserShape EraserShape
    {
        get => _eraserShape;
        internal set => Change( ref _eraserShape, value, ref _toolsRevision );
    }

    private bool _stickyNoteMode;

    /// <summary>
    /// Runtime-only armed Sticky note mode. It takes effect only with the Text tool, so a saved session records just that
    /// existing tool value and never gains a field.
    /// </summary>
    internal bool StickyNoteMode
    {
        get => _stickyNoteMode;
        set => Change( ref _stickyNoteMode, value, ref _toolsRevision );
    }

    public bool StickyNoteArmed => StickyNoteMode && Session.Tools.CurrentTool == Tool.Text;

    private Rgba _nextNoteColor = StickyNotes.DefaultColor;

    /// <summary>Background of the next note. Starts yellow; a numbered preset can restore another colour.</summary>
    public Rgba NextNoteColor
    {
        get => _nextNoteColor;
        internal set => Change( ref _nextNoteColor, value, ref _toolsRevision );
    }

    /// <summary>
    /// The next note's colour as the picker previews it, before Done keeps it; null with no picker open on it. It follows the pointer, so it
    /// counts in no revision: the toolbar reads it between rebuilds.
    /// </summary>
    public Rgba? PreviewNoteColor { get; internal set; }

    private float _spotlightMagnification;

    public float SpotlightMagnification
    {
        get => _spotlightMagnification;
        internal set => Change( ref _spotlightMagnification, value, ref _toolsRevision );
    }

    public bool CanMagnifySpotlight => !Backdrop.IsLive || Viewport.Frozen is not null;
}
