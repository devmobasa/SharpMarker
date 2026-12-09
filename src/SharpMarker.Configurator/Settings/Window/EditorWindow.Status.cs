using System.Collections.Immutable;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private void RefreshStatus( )
    {
        _statusStale = false;
        var dirty = IsDirty;
        var diagnostics = Snapshot.Diagnostics;
        var errors = SaveErrors( SaveScope.Both );
        var busy = _session.Save.IsBusy;
        var conflicts = diagnostics.Count( issue => issue.Kind == BindingIssueKind.Collision );
        _closing.IsVisible = _session.SettleCloseQuestion( dirty );
        ShowBusy( busy );
        _conflict.IsVisible = _session.Document.SaveConflict;
        SettingsLayout.ShowChoices( _stylesConflict, _session.Styles.SaveConflict );
        _broken.IsVisible = _session.Document.BrokenFile;
        _stylesBroken.IsVisible = _session.Styles.BrokenFile;
        _noticeRow.IsVisible = HasNotice;
        _bar.BorderThickness = new Thickness( 0, _noticeRow.IsVisible ? 0 : 1, 0, 0 );
        _noticeText.Text = NoticeText( );

        var loading = _session.Document.StatusInfo.Kind == DocumentStatusKind.Loading;
        _state.Text = _text.Editor.SaveStateCaption( loading, dirty );
        _state.Foreground = dirty ? CompanionTheme.Brushes.Text : CompanionTheme.Brushes.TextMuted;
        _dot.Fill = SaveIndicator( loading, dirty );
        _save.IsVisible = dirty && !_closing.IsVisible;
        _revert.SetAvailability( _save.IsVisible, !busy );
        _reload.IsVisible = !dirty;
        _save.IsEnabled = errors.IsEmpty && !busy;

        var (detail, brush) = Detail( errors, conflicts );
        _status.Text = detail;
        _status.Foreground = brush;
        _status.IsVisible = detail.Length > 0;
        RefreshMarkers( );
        UpdateSidebarStatus( );
    }

    private static IBrush SaveIndicator( bool loading, bool dirty )
    {
        if ( dirty )
        {
            return CompanionTheme.Brushes.Warning.Foreground;
        }

        return loading ? CompanionTheme.Brushes.TextFaint : CompanionTheme.Brushes.Success.Foreground;
    }

    private string NoticeText( )
    {
        var lines = new List<string>( 5 );
        if ( _closing.IsVisible )
        {
            lines.Add( _text.Editor.CloseQuestion );
        }

        if ( _conflict.IsVisible )
        {
            lines.Add( _text.Editor.ConfigConflict );
        }

        if ( _broken.IsVisible )
        {
            lines.Add( _text.Editor.ConfigBroken );
        }

        if ( _stylesConflict.IsVisible )
        {
            lines.Add( _text.Editor.StylesConflict );
        }

        if ( _stylesBroken.IsVisible )
        {
            lines.Add( _text.Editor.StylesBroken );
        }

        if ( _interfaceFontMessage is not null )
        {
            lines.Add( _interfaceFontMessage );
        }

        return string.Join( '\n', lines );
    }

    /// <summary>The save detail shows operation failures first, then current problems and the outcome of a partial save.</summary>
    private (string Text, IBrush Brush) Detail( ImmutableArray<string> errors, int conflicts )
    {
        if ( _lastFileOperation.SavedFile is null && (_lastFileOperation.Failure ?? _copyPath.Failure) is { } failure )
        {
            return (failure, CompanionTheme.Brushes.Danger.Foreground);
        }

        var validation = errors.IsEmpty ? null : _text.Editor.FixToSave( errors[0], errors.Length - 1 );
        var notes = DocumentNotes( );
        if ( _lastFileOperation.SavedFile is { } file )
        {
            return (_text.Editor.PartialSave( file, notes.Select( note => note.Text ), validation ), CompanionTheme.Brushes.Danger.Foreground);
        }

        if ( validation is not null )
        {
            return (validation, CompanionTheme.Brushes.Danger.Foreground);
        }

        if ( notes.Length > 0 )
        {
            var text = string.Join( '\n', notes.Select( note => note.Text ) );

            return (text, notes.Any( note => note.Failed ) ? CompanionTheme.Brushes.Danger.Foreground : CompanionTheme.Brushes.Warning.Foreground);
        }

        if ( !_session.Document.FontIssues.IsEmpty )
        {
            var issue = _session.Document.FontIssues[0];

            return (
                issue.Error == SettingsError.FontCatalogUnavailable
                    ? _text.Editor.FontCatalogUnavailable
                    : _text.Editor.FontUnavailable( issue.Key ), CompanionTheme.Brushes.Warning.Foreground);
        }

        if ( conflicts > 0 )
        {
            return (_text.Editor.BindingConflicts( conflicts ), CompanionTheme.Brushes.Warning.Foreground);
        }

        return ("", CompanionTheme.Brushes.TextMuted);
    }

    private bool HasNotice =>
        _interfaceFontMessage is not null || _closing.IsVisible || _conflict.IsVisible || _stylesConflict.IsVisible ||
        _broken.IsVisible || _stylesBroken.IsVisible;

    /// <summary>The status of each document that reports more than a routine one, the settings first, with whether it is a failure.</summary>
    private ImmutableArray<(string Text, bool Failed)> DocumentNotes( )
    {
        var notes = ImmutableArray.CreateBuilder<(string Text, bool Failed)>( );
        if ( Unusual( _session.Document.StatusInfo, "" ) is { } config )
        {
            notes.Add( config );
        }

        if ( Unusual( _session.Styles.StatusInfo, _text.Editor.StylesLabel ) is { } styles )
        {
            notes.Add( styles );
        }

        return notes.ToImmutable( );
    }

    /// <summary>The document's status line when it is not one of the routine ones, with the failure it reports.</summary>
    private (string Text, bool Failed)? Unusual( DocumentStatus status, string label )
    {
        if ( status.IsRoutine )
        {
            return null;
        }

        var message = _text.Documents.Format( status, _text.Keybindings, _text.Commands );

        return (label.Length > 0 ? _text.Editor.DocumentNote( label, message ) : message, status.IsFailure);
    }
}
