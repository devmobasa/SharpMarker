using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed partial class SaveBar
{
    /// <summary>Shows what the session holds now: whether edits are saved, what stops a save, the notice and which actions can run.</summary>
    internal void Refresh( )
    {
        var dirty = _flow.IsDirty;
        var errors = _flow.Errors( SaveScope.Both );
        var busy = _host.Session.Save.IsBusy;
        _closing.IsVisible = _host.Session.SettleCloseQuestion( dirty );
        ShowBusy( busy );
        ShowDraftOffer( dirty, busy );
        _conflict.IsVisible = _host.Session.Document.SaveConflict;
        SettingsLayout.ShowChoices( _stylesConflict, _host.Session.Styles.SaveConflict );
        _broken.IsVisible = _host.Session.Document.BrokenFile;
        _stylesBroken.IsVisible = _host.Session.Styles.BrokenFile;
        _noticeRow.IsVisible = HasNotice;
        _bar.BorderThickness = new Thickness( 0, _noticeRow.IsVisible ? 0 : 1, 0, 0 );
        _noticeText.Text = NoticeText( );

        var loading = _host.Session.Document.StatusInfo.Kind == DocumentStatusKind.Loading;
        _state.Text = Text.SaveStateCaption( loading, dirty );
        _state.Foreground = dirty ? CompanionTheme.Brushes.Text : CompanionTheme.Brushes.TextMuted;
        _dot.Fill = SaveIndicator( loading, dirty );
        _save.IsVisible = dirty && !_closing.IsVisible;
        _discard.SetAvailability( _save.IsVisible, !busy );
        _reload.IsVisible = !dirty;
        _save.IsEnabled = _flow.CanSave( SaveScope.Both );
        _problems.Show( [.. errors, .. UnusedSettings.Problems( _host.Session.Document, _host.Text( ) )], Text );

        var (detail, brush) = DetailText( errors );
        _status.Text = detail;
        _status.Foreground = brush;
        _status.IsVisible = detail.Length > 0;
    }

    /// <summary>The changes kept from the last time go over the saved settings, so restoring them waits until nothing else is unsaved.</summary>
    private void ShowDraftOffer( bool dirty, bool busy )
    {
        _draft.IsVisible = _flow.Draft.Offered is not null;
        _draft.IsEnabled = !busy;
        _restore.IsEnabled = !dirty;
        ToolTip.SetTip( _restore, dirty ? Text.RestoreBlocked : null );
    }

    /// <summary>While a save is written or the files are read, every action that saves, discards, reloads or closes waits.</summary>
    private void ShowBusy( bool busy )
    {
        _reload.IsEnabled = !busy;
        _conflict.IsEnabled = !busy;
        _stylesConflict.IsEnabled = !busy;
        _broken.IsEnabled = !busy;
        _stylesBroken.IsEnabled = !busy;
        _discardAndClose.IsEnabled = !busy;
        _saveAndClose.IsEnabled = !busy;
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
        var lines = new List<string>( );
        if ( _closing.IsVisible )
        {
            lines.Add( Text.CloseQuestion );
        }

        if ( _draft.IsVisible )
        {
            lines.Add( Text.DraftOffer );
        }

        if ( _conflict.IsVisible )
        {
            lines.Add( Text.ConfigConflict );
        }

        if ( _broken.IsVisible )
        {
            lines.Add( Text.ConfigBroken );
        }

        if ( _stylesConflict.IsVisible )
        {
            lines.Add( Text.StylesConflict );
        }

        if ( _stylesBroken.IsVisible )
        {
            lines.Add( Text.StylesBroken );
        }

        if ( _host.FontNotice( ) is { } fontNotice )
        {
            lines.Add( fontNotice );
        }

        return string.Join( '\n', lines );
    }

    /// <summary>The save detail shows operation failures first, then current problems and the outcome of a partial save.</summary>
    private (string Text, IBrush Brush) DetailText( ImmutableArray<SaveProblem> errors )
    {
        if ( _lastFileOperation.SavedFile is null && (_lastFileOperation.Failure ?? _copyPath.Failure) is { } failure )
        {
            return (failure, CompanionTheme.Brushes.Danger.Foreground);
        }

        var validation = errors.IsEmpty ? null : Text.FixToSave;
        var notes = DocumentNotes( );
        if ( _lastFileOperation.SavedFile is { } file )
        {
            return (Text.PartialSave( file, notes.Select( note => note.Text ), validation ), CompanionTheme.Brushes.Danger.Foreground);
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

        if ( !_host.Session.Document.FontIssues.IsEmpty )
        {
            var issue = _host.Session.Document.FontIssues[0];

            return (
                issue.Error == SettingsError.FontCatalogUnavailable
                    ? Text.FontCatalogUnavailable
                    : Text.FontUnavailable( issue.Key ), CompanionTheme.Brushes.Warning.Foreground);
        }

        var conflicts = _host.Session.Snapshot.Diagnostics.Count( issue => issue.Kind == BindingIssueKind.Collision );
        if ( conflicts > 0 )
        {
            return (Text.BindingConflicts( conflicts ), CompanionTheme.Brushes.Warning.Foreground);
        }

        return ("", CompanionTheme.Brushes.TextMuted);
    }

    private bool HasNotice =>
        _host.FontNotice( ) is not null || _closing.IsVisible || _draft.IsVisible || _conflict.IsVisible || _stylesConflict.IsVisible ||
        _broken.IsVisible || _stylesBroken.IsVisible;

    /// <summary>
    /// The status of each document that reports more than a routine one, the settings first, with whether it is a failure, and what a save does
    /// with the values of the settings file that could not be used.
    /// </summary>
    private ImmutableArray<(string Text, bool Failed)> DocumentNotes( )
    {
        var notes = ImmutableArray.CreateBuilder<(string Text, bool Failed)>( );
        if ( Unusual( UnusedSettings.WithoutProblems( _host.Session.Document.StatusInfo ), "" ) is { } config )
        {
            notes.Add( config );
        }

        notes.AddRange( UnusedSettings.Notes( _host.Session.Document, _host.Text( ) ).Select( note => (note, false) ) );

        if ( Unusual( _host.Session.Styles.StatusInfo, Text.StylesLabel ) is { } styles )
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

        var message = _host.Text( ).Documents.Format( status, _host.Text( ).Keybindings, _host.Text( ).Commands );

        return (label.Length > 0 ? Text.DocumentNote( label, message ) : message, status.IsFailure);
    }
}
