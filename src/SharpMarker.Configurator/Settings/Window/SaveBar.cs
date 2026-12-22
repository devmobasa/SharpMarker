using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The save bar and the notice above it: whether edits are saved, the settings file's path, the actions that save, discard and reload, the
/// close question, and the choices for a conflict or a broken file of either document, which act on that document alone. It shows what the
/// settings session holds and asks the save flow to act.
/// </summary>
internal sealed partial class SaveBar
{
    private readonly SaveHost _host;

    private readonly SaveFlow _flow;

    private readonly TextBlock _status = new( )
    {
        Name = EditorNames.SaveDetail,
        FontSize = CompanionTheme.Type.Description.Size,
        TextWrapping = TextWrapping.Wrap
    };

    private readonly TextBlock _state = new( )
    {
        Name = EditorNames.SaveState,
        FontSize = CompanionTheme.Type.Body.Size,
        FontWeight = CompanionTheme.Type.BodyStrong.Weight,
        VerticalAlignment = VerticalAlignment.Center
    };

    private readonly Ellipse _dot = new( ) { Width = CompanionTheme.Unit, Height = CompanionTheme.Unit, VerticalAlignment = VerticalAlignment.Center };

    private readonly SaveProblemList _problems;

    private readonly WrapPanel _closing = Choices( );

    private readonly WrapPanel _draft = Choices( );

    private readonly Button _restore = Action( "" );

    private readonly WrapPanel _conflict = Choices( );

    private readonly WrapPanel _stylesConflict = Choices( );

    private readonly Button _save = new( ) { Name = EditorNames.Save, IsDefault = true };

    private readonly Button _reload = new( ) { Name = EditorNames.Reload };

    private readonly Button _broken = new( ) { IsVisible = false };

    private readonly Button _stylesBroken = new( ) { Name = EditorNames.StylesBroken, IsVisible = false };

    private readonly Button _discardAndClose;

    private readonly Button _saveAndClose;

    private readonly CopyPathButton _copyPath = new( );

    private readonly Border _notice = new( );

    private readonly Border _noticeRow = new( );

    private readonly Border _bar = new( );

    private readonly TextBlock _noticeText = new( );

    private ConfirmAction _discard = null!;

    private (string? Failure, string? SavedFile) _lastFileOperation;

    internal SaveBar( SaveHost host, SaveFlow flow )
    {
        _host = host;
        _flow = flow;
        _problems = new( host.ShowProblem );
        _reload.Content = Text.Reload;
        _broken.Content = Text.ReplaceBroken;
        _stylesBroken.Content = Text.ReplaceBroken;

        _save.Click += async ( _, _ ) => await _flow.SaveAsync( new SaveRequest( ) );
        _reload.Click += async ( _, _ ) => await _flow.ReadAgainAsync( SaveScope.Both, discard: false );
        _copyPath.View.Click += async ( _, _ ) => await CopyPathAsync( );

        AddCloseButton( EditorNames.ContinueEditing, Text.ContinueEditing, ( ) =>
        {
            _flow.ContinueEditing( );

            return Task.CompletedTask;
        } );

        _discardAndClose = AddCloseButton( EditorNames.DiscardAndClose, Text.DiscardAndClose, ( ) =>
        {
            _flow.DiscardAndClose( );

            return Task.CompletedTask;
        } );

        _saveAndClose = AddCloseButton( EditorNames.SaveAndClose, Text.SaveAndClose, async ( ) => await _flow.SaveAsync( new SaveRequest( Close: true ) ) );
        _saveAndClose.Theme = CompanionTheme.Kit.PrimaryButton;

        AddDraftChoices( );
        _broken.Click += async ( _, _ ) => await _flow.SaveAsync( new SaveRequest( SaveScope.Config, ReplaceBrokenFile: true ) );
        _stylesBroken.Click += async ( _, _ ) => await _flow.SaveAsync( new SaveRequest( SaveScope.Styles, ReplaceBrokenFile: true ) );
        AddConflictChoices( _conflict, SaveScope.Config );
        AddConflictChoices( _stylesConflict, SaveScope.Styles );
    }

    /// <summary>The controls the shell keeps across a language switch, which a new shell takes over.</summary>
    internal IEnumerable<Control> ShellControls =>
    [
        _noticeRow,
        _bar,
        _closing,
        _draft,
        _conflict,
        _stylesConflict,
        _broken,
        _stylesBroken,
        _noticeText,
        _dot,
        _state,
        _status,
        _problems.View,
        _copyPath.View,
        _save,
        _reload
    ];

    /// <summary>What the bar says about saving now, such as why the last save failed or what stops one.</summary>
    internal string Detail => string.Join( '\n', _flow
        .Errors( SaveScope.Both )
        .Select( problem => problem.Text )
        .Prepend( _status.Text ) );

    private EditorText Text => _host.Text( ).Editor;

    /// <summary>A new save or read starts, so the outcome of the last one is no longer shown.</summary>
    internal void ForgetOutcome( ) => _lastFileOperation = default;

    /// <summary>A save or a read failed, which the next refresh says.</summary>
    internal void ReportFailure( string failure ) => _lastFileOperation = (failure, null);

    /// <summary>A save ended; <paramref name="savedFile"/> names the one file it wrote when it could not write both.</summary>
    internal void ReportSaved( string? savedFile ) => _lastFileOperation = (null, savedFile);

    /// <summary>An edit makes the question about discarding stale, so it is taken back.</summary>
    internal void WithdrawQuestion( ) => _discard.Withdraw( );

    /// <summary>The save action in the words of the page the pane shows.</summary>
    internal void ShowPageActions( bool colours )
    {
        _save.Content = colours ? Text.SaveAndApply : Text.Save;
    }

    /// <summary>The retained controls take the new words; the notice and the footer built next take the rest.</summary>
    internal void Retext( )
    {
        _reload.Content = Text.Reload;
        _broken.Content = Text.ReplaceBroken;
        _stylesBroken.Content = Text.ReplaceBroken;
        RetextChoices( _conflict );
        RetextChoices( _stylesConflict );
        RetextDraftChoices( );
        _problems.Forget( );
        foreach ( var button in _closing.Children.OfType<Button>( ) )
        {
            button.Content = button.Name switch
            {
                EditorNames.ContinueEditing => Text.ContinueEditing,
                EditorNames.DiscardAndClose => Text.DiscardAndClose,
                EditorNames.SaveAndClose => Text.SaveAndClose,
                _ => button.Content
            };
        }
    }

    private void RetextChoices( WrapPanel panel )
    {
        foreach ( var button in panel.Children.OfType<Button>( ) )
        {
            var discard = button.Name?.EndsWith( EditorNames.DiscardSuffix, StringComparison.Ordinal ) == true;
            button.Content = discard ? Text.DiscardAndReload : Text.Overwrite;
        }
    }

    private void RetextDraftChoices( )
    {
        foreach ( var button in _draft.Children.OfType<Button>( ) )
        {
            button.Content = button == _restore ? Text.Restore : Text.Discard;
        }
    }

    private async Task CopyPathAsync( )
    {
        if ( await _copyPath.CopyAsync( ( ) => _host.Window.Clipboard, _host.Session.Document.WritePath, _host.Text ) )
        {
            DispatcherTimer.RunOnce( ( ) => _copyPath.ShowCopyGlyph( Text ), CopyPathButton.CopiedTime );
        }

        _host.Refresh( );
    }

    /// <summary>What to do with the changes kept from the last time Settings closed; restoring waits while other changes are unsaved.</summary>
    private void AddDraftChoices( )
    {
        // discard
        var discard = Action( Text.Discard );
        discard.Name = EditorNames.DiscardDraft;
        discard.Click += ( _, _ ) => _flow.DeclineDraft( );

        _draft.Children.Add( discard );

        // restore
        _restore.Content = Text.Restore;
        _restore.Name = EditorNames.RestoreDraft;
        _restore.Click += async ( _, _ ) => await _flow.RestoreDraftAsync( );
        ToolTip.SetShowOnDisabled( _restore, true );

        _draft.Children.Add( _restore );
    }

    private void AddConflictChoices( WrapPanel panel, SaveScope scope )
    {
        var prefix = scope == SaveScope.Styles ? EditorNames.StylesConflict : EditorNames.Conflict;

        // discard
        var discard = Action( Text.DiscardAndReload );
        discard.Name = prefix + EditorNames.DiscardSuffix;
        discard.Click += async ( _, _ ) => await _flow.ReadAgainAsync( scope, discard: true );

        panel.Children.Add( discard );

        // overwrite
        var overwrite = Action( Text.Overwrite );
        overwrite.Name = prefix + EditorNames.ReplaceSuffix;
        overwrite.Click += async ( _, _ ) => await _flow.SaveAsync( new SaveRequest( scope, Overwrite: true ) );

        panel.Children.Add( overwrite );
    }

    private Button AddCloseButton( string name, string label, Func<Task> action )
    {
        var button = Action( label );
        button.Name = name;
        button.Height = 4 * CompanionTheme.Unit;
        button.Click += async ( _, _ ) => await action( );
        _closing.Children.Add( button );

        return button;
    }

    private static Button Action( string label ) => new( ) { Content = label, Theme = CompanionTheme.Kit.SecondaryButton, Height = 4.5 * CompanionTheme.Unit };

    private static WrapPanel Choices( ) => new( )
    {
        ItemSpacing = CompanionTheme.Unit,
        LineSpacing = CompanionTheme.Unit,
        ItemsAlignment = WrapPanelItemsAlignment.End,
        VerticalAlignment = VerticalAlignment.Center,
        IsVisible = false
    };
}
