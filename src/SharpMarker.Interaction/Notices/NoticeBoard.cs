using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Notices;

/// <summary>
/// The notice the status line leads with: its text, what kind of notice it is and when it goes. A notice uses the configured lifetime unless its
/// teller gives it another end. Only the screen sharing explanation is told during recording startup. Text, kind and end change
/// together, and each change counts in <see cref="Revision"/>, so a caller can tell whether a notice was told while it worked.
/// </summary>
public sealed class NoticeBoard
{
    private readonly InteractionClock _clock;

    private readonly Func<int> _duration;

    /// <summary>A recording hides ordinary notices with the chrome.</summary>
    private readonly Func<bool> _recording;

    internal NoticeBoard( InteractionClock clock, Func<bool> recording, Func<int> duration )
    {
        _clock = clock;
        _recording = recording;
        _duration = duration;
    }

    /// <summary>The notice shown, or null for none.</summary>
    public string? Text { get; private set; }

    internal int WaitingMessages { get; set; }

    internal NoticeKind Kind { get; private set; }

    /// <summary>When the notice goes, as a clock timestamp; null while none is shown.</summary>
    internal long? Deadline { get; private set; }

    /// <summary>How many times a notice was told or taken away.</summary>
    internal long Revision { get; private set; }

    internal ClosedNotice LastClosed { get; private set; }

    internal void Tell( string text ) => Tell( text, NoticeKind.General );

    internal void Tell( string text, NoticeKind kind )
    {
        if ( _recording( ) )
        {
            return;
        }

        RememberInfo( );
        ShowInfo( text, kind );
    }

    /// <summary>The notice told last goes at <paramref name="deadline"/> instead of after the configured lifetime.</summary>
    internal void LastsUntil( long deadline ) => Deadline = deadline;

    internal void ShowRecordingPortalPurpose( string text ) => Show( text, NoticeKind.RecordingPortalPurpose, null );

    internal bool ClearRecordingPortalPurpose( )
    {
        if ( Kind != NoticeKind.RecordingPortalPurpose )
        {
            return false;
        }

        Clear( );

        return true;
    }

    /// <summary>
    /// What <paramref name="request"/> asked the user for did not come. A failure is told. Without one the user cancelled, which says nothing and
    /// takes the request away, if it still shows.
    /// </summary>
    internal void EndRequest( string request, string? failure )
    {
        if ( failure is not null )
        {
            Tell( failure );
        }
        else if ( Text == request )
        {
            Clear( );
        }
    }

    /// <summary>Takes the notice off the screen, as one still showing when a recording starts would be in the video.</summary>
    internal void Clear( )
    {
        RememberInfo( );
        Show( null, NoticeKind.General, null );
    }

    /// <summary>The notice goes once its end has come.</summary>
    internal void Expire( long now )
    {
        if ( Deadline <= now )
        {
            Clear( );
        }
    }

    /// <summary>The notice as it is, to be put back with <see cref="Restore"/> when what replaced it should not have.</summary>
    internal (string? Text, NoticeKind Kind, long? Deadline) Save( ) => (Text, Kind, Deadline);

    internal void Restore( (string? Text, NoticeKind Kind, long? Deadline) saved ) => Show( saved.Text, saved.Kind, saved.Deadline );

    internal void Remember( ClosedNotice notice ) => LastClosed = notice;

    internal void Reopen( string text ) => ShowInfo( text, NoticeKind.General );

    private void ShowInfo( string text, NoticeKind kind ) => Show( text, kind, _clock.After( TimeSpan.FromMilliseconds( _duration( ) ) ) );

    private void RememberInfo( )
    {
        if ( Kind == NoticeKind.General && Text is { } text )
        {
            Remember( text );
        }
    }

    private void Show( string? text, NoticeKind kind, long? deadline )
    {
        Text = text;
        Kind = kind;
        Deadline = deadline;
        Revision++;
    }
}

/// <summary>The last eligible notice, keeping Info's existing string directly so replacements do not allocate.</summary>
internal union ClosedNotice( string, ClosedNotice.Result )
{
    internal sealed record Result( SurfaceId Id, string Text, NoticeAction Action, NoticeAction? Second, Func<bool> Stands );
}
