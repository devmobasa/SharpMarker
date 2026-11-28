namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishSessionsText : SessionsText
{
    public EnglishSessionsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _forget = transform( "Forget recent · {0}" );
        _recent = transform( "Open recent · {0}" );
        _title = transform( "Sessions · {0}" );
        NoRecent = transform( "No recent sessions · Escape Close" );
        EscapeClose = transform( "Escape Close" );
        _unsaved = transform( "not saved yet" );
        _saved = transform( "saved {0}" );
        _page = transform( "{0} page · {1}{2}" );
        _pages = transform( "{0} pages · {1}{2}" );
        _kib = transform( " · {0} KiB of images" );
        _mb = transform( " · {0:0.0} MB of images" );
        CloseManageSessionsFirst = transform( "Close Manage sessions first" );
        New = transform( "New…" );
        Open = transform( "Open…" );
        Save = transform( "Save" );
        SaveAs = transform( "Save As…" );
        Rename = transform( "Rename…" );
        SaveSanitizedCopy = transform( "Save sanitized copy…" );
        Info = transform( "Session info" );
        Clear = transform( "Clear session" );
        DefaultSession = transform( "Default session" );
        _backTo = transform( "Back to {0}" );
        _returnedTo = transform( "Returned to {0}" );
        _cleared = transform( "Cleared session {0}; the recovery copy {1} keeps the previous drawing" );
        _clearRefusedAtRecovery = transform( "{0}; clear refused; continuing in the saved recovery copy {1}" );
        _noSavedFile = transform( "Session {0}: no saved file yet" );
        _backupOnly = transform( "Session {0}: {1}, backup {2}" );
        _described = transform( "Session {0}: {1}" );
        _body = transform( "{0} · {1} · {2} · {3} · {4} · {5}{6}{7}" );
        _noRoot = transform( "no primary file" );
        _rootUnreadable = transform( "primary file unreadable ({0})" );
        _unreadable = transform( "Session {0}: saved file unreadable ({1}), no readable backup" );
        _missingImage = transform( " · 1 image missing" );
        _missingImages = transform( " · {0} images missing" );
        _board = transform( "{0} board" );
        _boards = transform( "{0} boards" );
        _pageCount = transform( "{0} page" );
        _pageCounts = transform( "{0} pages" );
        _shape = transform( "{0} shape" );
        _shapes = transform( "{0} shapes" );
        _history = transform( "history" );
        _noHistory = transform( "no history" );
        _bytes = transform( "{0} B" );
        _kibibytes = transform( "{0:0.0} KiB" );
        _mebibytes = transform( "{0:0.0} MiB" );
    }

    public override string CloseManageSessionsFirst { get; }

    public override string New { get; }

    public override string Open { get; }

    public override string Save { get; }

    public override string SaveAs { get; }

    public override string Rename { get; }

    public override string SaveSanitizedCopy { get; }
}
