using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Foundation;

namespace SharpMarker.Configurator;

/// <summary>
/// Saving, reading again and closing over both documents: one gate for every save, the close question around saves, and the owner's exit,
/// which waits for a save. The settings session holds the documents and the save session; <see cref="Bar"/> and the window follow it each
/// time the window refreshes its status, so no refresh can make a save possible while one runs.
/// </summary>
internal sealed class SaveFlow
{
    /// <summary>How many unexpected failures one window outlives; a control that fails at every frame passes it at once.</summary>
    private const int MaximumFailures = 20;

    private readonly SaveHost _host;

    private readonly OwnerExitDrain _ownerExit = new( );

    private int _failures;

    internal SaveFlow( SaveHost host )
    {
        _host = host;
        Draft = new( host.Session );
        Bar = new( host, this );
    }

    /// <summary>The draft that keeps unsaved changes when Settings must close without asking.</summary>
    internal RecoveryDraft Draft { get; }

    internal SaveBar Bar { get; }

    /// <summary>Whether anything is unsaved: either document, or a draft the settings could not take.</summary>
    internal bool IsDirty => _host.Session.IsDirty || !_host.DraftProblems( ).IsEmpty;

    /// <summary>How many changes a discard would lose, the drafts the settings could not take included.</summary>
    internal int UnsavedCount => UnsavedChanges.Count( _host.Session ) + _host.DraftProblems( ).Length;

    /// <summary>
    /// The owner ends, or the session does: there is no time to ask, so what is unsaved goes to the draft and a save being written finishes.
    /// The draft is written first, in case the process does not live as long as the save, and again after it, for what the save left.
    /// </summary>
    internal async Task DrainForOwnerExitAsync( )
    {
        _ownerExit.BeginExit( );
        _host.Window.IsEnabled = false;
        Draft.Keep( );
        await _ownerExit.ActiveSave;
        Draft.Keep( );
    }

    /// <summary>
    /// A failure that no handler expected, which would close the window: what is unsaved goes to the draft first, then the save bar says so and
    /// the window stays open. Says no once memory has run out or failures keep coming, when staying open would only repeat them.
    /// </summary>
    internal bool SurviveFailure( Exception error )
    {
        Console.Error.WriteLine( error );
        Draft.Keep( );
        _failures++;
        if ( error is OutOfMemoryException || _failures > MaximumFailures )
        {
            return false;
        }

        Bar.ReportFailure( _host.Text( ).Editor.UnexpectedFailure );
        _host.Refresh( );

        return true;
    }

    /// <summary>Puts the changes kept from the last time back as unsaved edits; the pages are built again over them.</summary>
    internal async Task RestoreDraftAsync( )
    {
        if ( !IsDirty )
        {
            await ReadAsync( ( ) => _host.Session.ReadAsync( Draft.RestoreAsync ), asked: true );
        }
    }

    internal void DeclineDraft( )
    {
        Draft.Decline( );
        _host.Refresh( );
    }

    /// <summary>The one gate every save goes through: no save is being written, the window is not closing, and something may be written.</summary>
    internal bool CanSave( SaveScope scope ) => _host.Session.AcceptsSave && Writable( scope ) is not null;

    /// <summary>
    /// The documents a save of <paramref name="scope"/> writes. A problem in one document does not hold back the unsaved edits of the other,
    /// so a save of both then writes the other alone; none when nothing that is unsaved may be written.
    /// </summary>
    private SaveScope? Writable( SaveScope scope )
    {
        if ( Errors( scope ).IsEmpty )
        {
            return scope;
        }

        if ( scope != SaveScope.Both )
        {
            return null;
        }

        if ( _host.Session.Document.Dirty && Errors( SaveScope.Config ).IsEmpty )
        {
            return SaveScope.Config;
        }

        return _host.Session.Styles.Dirty && Errors( SaveScope.Styles ).IsEmpty ? SaveScope.Styles : null;
    }

    /// <summary>What stops a save of these documents: binding errors and drafts not taken for the settings, problems for the style library.</summary>
    internal ImmutableArray<SaveProblem> Errors( SaveScope scope ) => scope switch
    {
        SaveScope.Config => [.. BindingProblems( ), .. _host.DraftProblems( )],
        SaveScope.Styles => StyleProblems( ),
        _ => [.. BindingProblems( ), .. StyleProblems( ), .. _host.DraftProblems( )]
    };

    private IEnumerable<SaveProblem> BindingProblems( )
    {
        var text = _host.Text( );

        return _host.Session
            .Snapshot.Diagnostics.Where( issue => issue.Kind != BindingIssueKind.Collision )
            .Select( issue => new SaveProblem( text.Keybindings.Issue( issue, text.Commands ), KeybindingNames.Section, issue.Command.Value ) );
    }

    private ImmutableArray<SaveProblem> StyleProblems( )
    {
        var text = _host.Text( );

        return
        [
            .. _host.Session.StyleIssues( )
                .Select( issue => new SaveProblem( text.Presets.Describe( issue, text.Documents ), ConfiguratorSections.Presets, issue.Key ) )
        ];
    }

    /// <summary>
    /// Reload reads both files again, and a discard does so taking back the edits of the documents it is for; a page is built again when
    /// either document took the new text. Nothing saves, reads or closes without saving while the files are read, and a read that fails says
    /// why in the status line.
    /// </summary>
    internal Task ReadAgainAsync( SaveScope scope, bool discard ) => ReadAsync( ( ) => _host.Session.ReadAgainAsync( scope, discard ), asked: true );

    /// <summary>The watch of the settings file found it at <paramref name="version"/>.</summary>
    internal Task FoundConfigAsync( SettingsVersion? version )
    {
        _host.Session.FoundConfig( version );

        return FollowFilesAsync( );
    }

    internal Task FoundStylesAsync( SettingsVersion? version )
    {
        _host.Session.FoundStyles( version );

        return FollowFilesAsync( );
    }

    /// <summary>
    /// Follows the files that another program changed: with nothing unsaved the pages show the new text, and otherwise the notice says at once
    /// what a save would find. While a save or another read runs or the window closes this does nothing; each looks again when it ends.
    /// </summary>
    private async Task FollowFilesAsync( )
    {
        if ( _host.Session.HasFoundChange )
        {
            await ReadAsync( ( ) => _host.Session.ReadAsync( FollowAsync ), asked: false );
        }
    }

    private Task<bool> FollowAsync( ) => _host.Session.FollowAsync( keep: !_host.DraftProblems( ).IsEmpty );

    /// <summary>A change found while a save or a read ran, which had to wait for it.</summary>
    private void FollowLater( )
    {
        if ( _host.Session.HasFoundChange )
        {
            Dispatcher.UIThread.Post( ( ) => _ = FollowFilesAsync( ) );
        }
    }

    /// <param name="asked">Whether the user asked for the read, which then replaces what the save bar says about the last one.</param>
    private async Task ReadAsync( Func<Task<bool>> read, bool asked )
    {
        if ( !_host.Session.StartReading( ) )
        {
            return;
        }

        using var focus = WaitFocus.Keep( _host.Window, _host.Pages( ).FocusIdentity( ) );
        if ( asked )
        {
            Bar.ForgetOutcome( );
        }

        _host.Refresh( );

        try
        {
            if ( await read( ) )
            {
                _host.Pages( ).CloseFlyouts( );
                _host.ShowRead( focus );
            }
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            Bar.ReportFailure( _host.Text( ).Editor.ReadFailure );
            await Console.Error.WriteLineAsync( error.ToString( ) );
        }

        SettleDraft( );
        _host.Refresh( );
        FollowLater( );
    }

    /// <summary>Once nothing is unsaved, by a save, a discard or an edit undone by hand, a draft of those edits has nothing left to keep.</summary>
    private void SettleDraft( )
    {
        if ( !IsDirty )
        {
            Draft.Settle( );
        }
    }

    /// <summary>
    /// Every save goes through here, from the Save button, Ctrl+S, Save and close, the conflict and broken-file choices and Apply shortcut:
    /// one gate, then the save session says a save runs until it finishes. Says whether the save was complete: written, with nothing left
    /// unsaved.
    /// </summary>
    internal async Task<bool> SaveAsync( SaveRequest request )
    {
        if ( !_host.Session.AcceptsSave || Writable( request.Scope ) is not { } writable )
        {
            _host.ShowDraftProblems( );
            _host.Refresh( );

            return false;
        }

        Bar.ForgetOutcome( );
        using var focus = WaitFocus.Keep( _host.Window );
        _host.Session.StartSaving( request, _host.Pages( ).FocusIdentity( ) );
        var completion = _ownerExit.SaveStarted( );
        _host.Refresh( );
        var saved = false;
        try
        {
            saved = await SaveDocumentsAsync( request with { Scope = writable } );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            Bar.ReportFailure( _host.Text( ).Editor.SaveFailure( error.Message ) );
            await Console.Error.WriteLineAsync( DocumentDiagnostics.ExceptionInvariant( error.Message ) );
        }
        finally
        {
            _host.Session.FinishSaving( saved && !IsDirty, IsDirty );
            SettleDraft( );
            _ownerExit.SaveFinished( completion );
            _host.Refresh( );
            FollowLater( );
        }

        if ( _host.Session.Save is SaveSession.Closing )
        {
            _host.Window.Close( );
        }

        return saved && !IsDirty;
    }

    /// <summary>Writes the documents the request is for; a complete save, one that leaves nothing unsaved, applies the saved language.</summary>
    private async Task<bool> SaveDocumentsAsync( SaveRequest request )
    {
        if ( request.Scope != SaveScope.Styles )
        {
            await _host.ValidateLocations( );
        }

        var (saved, partialSaveFile) = await _host.Session.WriteAsync( request );
        Bar.ReportSaved( partialSaveFile ?? SavedAlone( request.Scope ) );

        if ( saved && !IsDirty )
        {
            _host.ApplyLanguage( );
        }

        return saved;
    }

    /// <summary>The one file a save wrote while the other document stays unsaved, which the save bar then names.</summary>
    private string? SavedAlone( SaveScope scope ) => scope switch
    {
        SaveScope.Config when !_host.Session.Document.Dirty && _host.Session.Styles.Dirty => PathNames.ConfigJson,
        SaveScope.Styles when !_host.Session.Styles.Dirty && _host.Session.Document.Dirty => PathNames.StylesJson,
        _ => null
    };

    /// <summary>The Save button's action, for the keyboard: nothing when there is nothing to save or the save gate refuses.</summary>
    internal void SaveWithShortcut( )
    {
        if ( IsDirty && CanSave( SaveScope.Both ) )
        {
            _ = SaveAsync( new SaveRequest( ) );
        }
    }

    /// <summary>A close with unsaved edits asks first; asked while a save runs, the question shows once the save is done if anything is left.</summary>
    internal void AskBeforeClosing( WindowClosingEventArgs args )
    {
        if ( _ownerExit.Exiting )
        {
            return;
        }

        if ( !_host.Session.HoldClose( IsDirty ) )
        {
            // The close goes ahead: everything is saved, or the user said to discard it.
            Draft.Settle( );

            return;
        }

        args.Cancel = true;
        _host.Refresh( );
    }

    internal void ContinueEditing( )
    {
        _host.Session.ContinueEditing( );
        _host.Refresh( );
    }

    /// <summary>Closes without saving; while a save is being written it waits, as what it would discard may already be on its way to disk.</summary>
    internal void DiscardAndClose( )
    {
        if ( _host.Session.CloseWithoutSaving( ) )
        {
            _host.Window.Close( );
        }
    }
}

/// <summary>What saving and the save bar borrow from the window.</summary>
/// <param name="Window">The window that closes, waits and keeps the focus.</param>
/// <param name="Text">The window's text, asked for each time, as a language switch replaces it.</param>
/// <param name="Session">The settings and the style library, with the save session over both.</param>
/// <param name="DraftProblems">What is wrong with each draft on the pages that the settings could not take; such a draft is unsaved too.</param>
/// <param name="ShowDraftProblems">Marks those drafts on their fields.</param>
/// <param name="ShowProblem">Opens the page a problem is on and brings the problem into view.</param>
/// <param name="FontNotice">What the interface font lacks for the language, when it lacks something.</param>
/// <param name="ResetAll">The button that resets every setting, made again for each footer.</param>
/// <param name="ValidateLocations">Checks the folders a save of the settings names, where the platform needs it.</param>
/// <param name="Pages">What the pages built now would lose when a save or a read builds them again, such as the focus.</param>
/// <param name="ApplyLanguage">Shows the window in the language the saved settings name.</param>
/// <param name="ShowRead">Shows what a read took from the files, giving the focus back as the wait would.</param>
/// <param name="Refresh">Brings the window's status up to date, the save bar included.</param>
internal sealed record SaveHost(
    Window Window,
    Func<ConfiguratorText> Text,
    SettingsSession Session,
    Func<ImmutableArray<SaveProblem>> DraftProblems,
    Action ShowDraftProblems,
    Action<SaveProblem> ShowProblem,
    Func<string?> FontNotice,
    Func<Control> ResetAll,
    Func<Task> ValidateLocations,
    Func<LanguageSwitch> Pages,
    Action ApplyLanguage,
    Action<WaitFocus> ShowRead,
    Action Refresh );
