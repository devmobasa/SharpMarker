using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

/// <summary>The panel's side of the drawing shortcuts: the notice that tells how to return to Draw, and a press that shows ink.</summary>
internal sealed partial class PreviewPanel : IPreviewShortcutsHost
{
    private readonly string _settingsPath;

    private string? _shortcutNotice;

    /// <summary>The global drawing shortcuts, their saved settings and the hold a held shortcut keeps.</summary>
    internal PreviewShortcuts Shortcuts { get; }

    internal string ShortcutStatus => _shortcutStatus.Text ?? string.Empty;

    internal string ReturnToDrawInstruction
    {
        get
        {
            var shortcut = Shortcuts.RegisteredShortcut( PreviewShortcutAction.Toggle ) ?? Shortcuts.RegisteredShortcut( PreviewShortcutAction.Passthrough );
            var menu = OperatingSystem.IsWindows( ) ? "choose Draw from the tray" : "choose Draw from the menu";

            var keys = _foregroundReturn.HasTemporaryF6 ? "F6" : null;
            if ( shortcut is { } gesture )
            {
                keys = keys is null ? Shortcuts.DisplayShortcut( gesture ) : $"{keys} or {Shortcuts.DisplayShortcut( gesture )}";
            }

            return keys is not null ? $"Press {keys} or {menu}." : $"{char.ToUpperInvariant( menu[0] )}{menu[1..]}.";
        }
    }

    private void RefreshPassthroughNotice( string prefix = "" )
    {
        if ( _overlay.IsVisible && PassesClicks )
        {
            var f6 = _foregroundReturn.TemporaryF6Error is { } status ? $"F6 is unavailable ({PreviewShortcuts.ShortcutError( status )}). " : "";
            TellShortcutNotice( $"{prefix}Pass through is active. Clicks reach other apps. {f6}{ReturnToDrawInstruction}" );
        }
    }

    private void TellShortcutNotice( string notice )
    {
        _shortcutNotice = notice;
        _status.Text = notice;
        _session.Controller.Tell( notice );
        _canvas.RequestFrame( );
    }

    private void ClearShortcutNotice( )
    {
        if ( _shortcutNotice is not null )
        {
            if ( _status.Text == _shortcutNotice )
            {
                _status.Text = _session.Notice;
            }

            _shortcutNotice = null;
        }
    }

    private bool IsCurrentDrawingShortcut( PreviewShortcutAction action, object press, long epoch ) =>
        OverlayRefusal( ) is null && _lifecycle.IsCurrent( epoch ) && Shortcuts.IsCurrentPress( action, press );

    private void ApplyDrawingShortcut( PreviewShortcutAction action )
    {
        _changingMode = true;
        try
        {
            if ( !_overlay.IsVisible )
            {
                _session.Suspend( );
                _session.Controller.ApplyShowAtStart( );
            }

            if ( action == PreviewShortcutAction.Hold )
            {
                Shortcuts.ApplyShortcutHold( );
            }
            else
            {
                var command = action == PreviewShortcutAction.Stroke ? CommandNames.PassthroughDrawStroke : CommandNames.TogglePassthrough;
                _session.Execute( command );
            }
        }
        finally
        {
            _changingMode = false;
        }
    }

    bool IPreviewShortcutsHost.Quitting => _quitting;

    bool IPreviewShortcutsHost.Busy => _busy;

    bool IPreviewShortcutsHost.HasProfile => _profile is not null;

    void IPreviewShortcutsHost.BeginBusy( ) => BeginBusy( );

    void IPreviewShortcutsHost.EndBusy( ) => EndBusy( );

    void IPreviewShortcutsHost.HideOverlay( ) => HideOverlay( );

    void IPreviewShortcutsHost.ToggleDrawing( ) => ToggleDrawing( );

    void IPreviewShortcutsHost.BeginDrawingShortcut( PreviewShortcutAction action )
    {
        if ( RefuseOverlay( ) )
        {
            return;
        }

        var epoch = _lifecycle.Epoch;
        var press = Shortcuts.BeginPress( action );
        RefreshDisplays( );
        if ( _screen is null || !IsCurrentDrawingShortcut( action, press, epoch ) )
        {
            return;
        }

        ApplyDrawingShortcut( action );
        if ( !IsCurrentDrawingShortcut( action, press, epoch ) )
        {
            return;
        }

        if ( _overlay.IsVisible )
        {
            EnginePassthroughChanged( );
        }
        else
        {
            RevealOverlay( PassesClicks );
        }

        _canvas.RequestFrame( );
        StateChanged?.Invoke( );
    }

    void IPreviewShortcutsHost.RequestFrame( ) => _canvas.RequestFrame( );

    void IPreviewShortcutsHost.ReportStatus( string message ) => _status.Text = message;

    void IPreviewShortcutsHost.ShowShortcutStatus( string message ) => _shortcutStatus.Text = message;

    void IPreviewShortcutsHost.ReportShortcutStatus( string message )
    {
        _shortcutStatus.Text = message;
        Console.WriteLine( message );
        StateChanged?.Invoke( );
    }

    void IPreviewShortcutsHost.ShowChoice( PreviewShortcutAction action, string text ) => _shortcutChoices[action].Text = text;

    void IPreviewShortcutsHost.RefreshPassthroughNotice( ) => RefreshPassthroughNotice( );
}
