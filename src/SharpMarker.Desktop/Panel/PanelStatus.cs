using Avalonia.Controls;
using Avalonia.Media;

namespace SharpMarker.Desktop;

/// <summary>Holds the panel status line and the temporary shortcut notice that overrides it.</summary>
internal sealed class PanelStatus
{
    private readonly PreviewSession _session;

    private readonly TextBlock _control = new( ) { TextWrapping = TextWrapping.Wrap };

    private string? _shortcutNotice;

    internal PanelStatus( PreviewSession session )
    {
        ArgumentNullException.ThrowIfNull( session );

        _session = session;
    }

    internal TextBlock Control => _control;

    internal string Text => _control.Text ?? string.Empty;

    internal void Set( string text ) => _control.Text = text;

    internal void ShowHostNotice( string text )
    {
        _shortcutNotice = null;
        _control.Text = text;
    }

    internal void ShowShortcutNotice( string notice )
    {
        _shortcutNotice = notice;
        _control.Text = notice;
    }

    internal void ClearShortcutNotice( )
    {
        if ( _shortcutNotice is not null )
        {
            if ( _control.Text == _shortcutNotice )
            {
                _control.Text = _session.Notice;
            }

            _shortcutNotice = null;
        }
    }

    internal void Refresh( ) => _control.Text = _shortcutNotice ?? _session.Notice;
}
