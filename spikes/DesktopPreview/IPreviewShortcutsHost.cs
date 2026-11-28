namespace SharpMarker.DesktopPreview;

/// <summary>What the drawing shortcuts ask of the panel that shows them. Every member is read or called on the owner thread.</summary>
internal interface IPreviewShortcutsHost
{
    bool Quitting { get; }

    /// <summary>Whether a file action, a dialog or the start's recovery holds the panel.</summary>
    bool Busy { get; }

    /// <summary>Whether the Windows profile was read, so a changed shortcut can be saved beside it.</summary>
    bool HasProfile { get; }

    /// <summary>Holds the panel, as a file action does, until <see cref="EndBusy"/>.</summary>
    void BeginBusy( );

    void EndBusy( );

    void HideOverlay( );

    /// <summary>Draws, or hides ink, as the Toggle drawing shortcut does.</summary>
    void ToggleDrawing( );

    /// <summary>Starts drawing for a hold, stroke or passthrough shortcut, unless ink may not show now, which the status line then tells.</summary>
    void BeginDrawingShortcut( PreviewShortcutAction action );

    void RequestFrame( );

    /// <summary>Shows a message in the panel's status line.</summary>
    void ReportStatus( string message );

    /// <summary>Shows why a shortcut was not changed.</summary>
    void ShowShortcutStatus( string message );

    /// <summary>Shows and logs the registered shortcuts after they changed.</summary>
    void ReportShortcutStatus( string message );

    /// <summary>Shows the recorded or applied choice for <paramref name="action"/>.</summary>
    void ShowChoice( PreviewShortcutAction action, string text );

    /// <summary>Tells again how to return from Pass through, which names the registered shortcuts.</summary>
    void RefreshPassthroughNotice( );
}
