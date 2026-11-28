namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// The state revisions at one moment. Each counts the changes of the state it covers, so a retained surface keys what it built on the few
/// it reads instead of copying every input it shows; <see cref="AppState.Revisions"/> says what each covers.
/// </summary>
internal readonly record struct StateRevisions( long Session, long Tools, long Selection, long Toolbar, long Chrome, long View );

/// <summary>
/// The revisions. A setter of the state a revision covers counts a change only when the value differs as the surfaces compared it: by
/// reference for the session, the configuration and the settings records, by value otherwise. State that no retained surface keys on is
/// left out: the live previews of a stroke, a picker or a palette step (the overlay, <see cref="PreviewTools"/>,
/// <see cref="PreviewNoteColor"/>), which change with every pointer move, and the bookkeeping of input, boards and outputs that only
/// commands read. The notice and the activity history count their own changes, in <see cref="NoticeBoard.Revision"/> and the history's
/// version.
/// </summary>
public sealed partial class AppState
{
    private long _sessionRevision;

    private long _toolsRevision;

    private long _selectionRevision;

    private long _toolbarRevision;

    private long _chromeRevision;

    private long _viewRevision;

    /// <summary>
    /// What each revision counts now. <c>Session</c>: every session <see cref="Publish"/> puts in place, with its document, pages and tools.
    /// <c>Tools</c>: the tool choices kept beside the session, which are the eraser's mode and brush, Sticky note mode, the next note's
    /// colour, Spotlight's magnification and the style library. <c>Selection</c>: the selection and its primary shape. <c>Toolbar</c>: the
    /// toolbar's settings as shown, a palette preview's included. <c>Chrome</c>: the configuration, the chrome mode and the recording's
    /// stage, the status line's and the input HUD's options as shown, whether the status line, zoom pill and floating badge are wanted, the
    /// colour profile, the version, the monitor named and counted, and the interface text and command catalogue the runtime holds.
    /// <c>View</c>: the viewport, with its size, zoom, pan, offset, lock and frozen pixels.
    /// </summary>
    internal StateRevisions Revisions =>
        new( _sessionRevision, _toolsRevision + StyleLibrary.Revision, _selectionRevision, _toolbarRevision, _chromeRevision, _viewRevision );

    /// <summary>The runtime replaced the interface text or the command catalogue, which it holds and the chrome shows.</summary>
    internal void CountChromeChange( ) => _chromeRevision++;

    /// <summary>Keeps <paramref name="value"/>, counting a change in <paramref name="revision"/> when it differs by value from the one kept.</summary>
    private static void Change<T>( ref T field, T value, ref long revision )
    {
        if ( !EqualityComparer<T>.Default.Equals( field, value ) )
        {
            revision++;
        }

        field = value;
    }

    /// <summary>Keeps <paramref name="value"/>, counting a change in <paramref name="revision"/> when it is another instance than the one kept.</summary>
    private static void Replace<T>( ref T field, T value, ref long revision ) where T : class?
    {
        if ( !ReferenceEquals( field, value ) )
        {
            revision++;
        }

        field = value;
    }
}
