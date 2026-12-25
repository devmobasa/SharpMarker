namespace SharpMarker.Desktop;

/// <summary>The panel's side of the drawing shortcuts: the notice that tells how to return to Draw, and a press that shows ink.</summary>
internal sealed partial class PreviewPanel : IPreviewShortcutsHost
{
    /// <summary>The global drawing shortcuts, their saved settings and the hold a held shortcut keeps.</summary>
    internal PreviewShortcuts Shortcuts { get; }

    internal string ShortcutStatus => _shortcutControls.StatusText;

    internal string ReturnToDrawInstruction => _overlay.ReturnToDrawInstruction;

    bool IPreviewShortcutsHost.Quitting => _gate.Quitting;

    bool IPreviewShortcutsHost.Busy => _gate.Busy;

    bool IPreviewShortcutsHost.HasProfile => _profile.HasProfile;

    void IPreviewShortcutsHost.BeginBusy( ) => _gate.BeginBusy( );

    void IPreviewShortcutsHost.EndBusy( ) => _gate.EndBusy( );

    void IPreviewShortcutsHost.HideOverlay( ) => HideOverlay( );

    void IPreviewShortcutsHost.ToggleDrawing( ) => ToggleDrawing( );

    void IPreviewShortcutsHost.BeginDrawingShortcut( PreviewShortcutAction action ) => _overlay.BeginDrawingShortcut( action );

    void IPreviewShortcutsHost.RequestFrame( ) => _canvas.RequestFrame( );

    void IPreviewShortcutsHost.ReportStatus( string message ) => _status.Set( message );

    void IPreviewShortcutsHost.ShowShortcutStatus( string message ) => _shortcutControls.ShowStatus( message );

    void IPreviewShortcutsHost.ReportShortcutStatus( string message )
    {
        _shortcutControls.ShowStatus( message );
        Console.WriteLine( message );
        StateChanged?.Invoke( );
    }

    void IPreviewShortcutsHost.ShowChoice( PreviewShortcutAction action, string text ) => _shortcutControls.ShowChoice( action, text );

    void IPreviewShortcutsHost.RefreshPassthroughNotice( ) => _overlay.RefreshPassthroughNotice( );
}
