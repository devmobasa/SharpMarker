using System.Collections.Immutable;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>
/// The save bar over both documents: one gate for every save, the close question around saves, and what stays usable while a save is
/// written. The settings session holds the documents and the save session; the controls follow it in <see cref="RefreshStatus"/>, so no
/// refresh can make a save possible while one runs. A conflict or a broken file of the style library has its own notice and choices, which
/// act on that document alone.
/// </summary>
public sealed partial class EditorWindow
{
    private readonly OwnerExitDrain _ownerExit = new( );

    internal async Task DrainSaveForOwnerExitAsync( )
    {
        _ownerExit.BeginExit( );
        IsEnabled = false;
        await _ownerExit.ActiveSave;
    }

    private readonly Button _discardAndClose;

    private readonly Button _saveAndClose;

    /// <summary>Whether anything is unsaved: either document, or a toggle shortcut draft the settings could not take.</summary>
    private bool IsDirty => _session.IsDirty || !IsToggleShortcutDraftValid( );

    /// <summary>The style library an embedder did not supply: the file beside the settings file, which the application replaces with its own.</summary>
    private static StyleLibraryDocument DefaultStyles( ConfigurationDocument document ) =>
        new( new StyleLibraryStore( Path.Combine( Path.GetDirectoryName( document.WritePath ) ?? "", PathNames.StylesJson ) ) );

    /// <summary>
    /// The one gate every save goes through: no save is being written, the window is not closing, and nothing stops the documents the save
    /// writes, the toggle shortcut draft included.
    /// </summary>
    private bool CanSave( SaveScope scope ) => _session.AcceptsSave && SaveErrors( scope ).IsEmpty;

    /// <summary>What stops a save of these documents: binding errors and an invalid toggle shortcut for the settings, problems for the style library.</summary>
    private ImmutableArray<string> SaveErrors( SaveScope scope )
    {
        var errors = ImmutableArray.CreateBuilder<string>( );
        if ( scope != SaveScope.Styles )
        {
            errors.AddRange( Snapshot
                .Diagnostics.Where( issue => issue.Kind != BindingIssueKind.Collision )
                .Select( issue => _text.Keybindings.Issue( issue, _text.Commands ) ) );
        }

        if ( scope != SaveScope.Config )
        {
            errors.AddRange( _session.StyleIssues( ).Select( issue => _text.Presets.Describe( issue, _text.Documents ) ) );
        }

        if ( scope != SaveScope.Styles && !IsToggleShortcutDraftValid( ) )
        {
            errors.Add( _text.Background.ShortcutInvalid );
        }

        return errors.ToImmutable( );
    }

    /// <summary>
    /// Reload reads both files again, and a discard does so taking back the edits of the documents it is for; a page is built again when
    /// either document took the new text. Nothing saves, reads or closes without saving while the files are read, and a read that fails says
    /// why in the status line.
    /// </summary>
    private async Task ReadAgainAsync( SaveScope scope, bool discard )
    {
        if ( !_session.StartReading( ) )
        {
            return;
        }

        using var focus = WaitFocus.Keep( this );
        _lastFileOperation = default;
        RefreshStatus( );

        try
        {
            if ( await _session.ReadAgainAsync( scope, discard ) && !ApplySavedLanguage( focus ) )
            {
                Rebuild( );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            _lastFileOperation = (_text.Editor.ReadFailure, null);
            await Console.Error.WriteLineAsync( error.ToString( ) );
        }

        RefreshStatus( );
    }

    /// <summary>
    /// Every save goes through here, from the Save button, Ctrl+S, Save and close, the conflict and broken-file choices and Apply shortcut:
    /// one gate, then the save session says a save runs until it finishes. Says whether the save was complete: written, with nothing left
    /// unsaved.
    /// </summary>
    private async Task<bool> SaveAsync( SaveRequest request )
    {
        if ( !CanSave( request.Scope ) )
        {
            ValidateToggleShortcutDraft( );
            RefreshStatus( );

            return false;
        }

        _lastFileOperation = default;
        using var focus = WaitFocus.Keep( this );
        _session.StartSaving( request, _languageSwitch.FocusIdentity( ) );
        var completion = _ownerExit.SaveStarted( );
        RefreshStatus( );
        var saved = false;
        try
        {
            saved = await SaveDocumentsAsync( request );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            _lastFileOperation = (_text.Editor.SaveFailure( error.Message ), null);
            await Console.Error.WriteLineAsync( DocumentDiagnostics.ExceptionInvariant( error.Message ) );
        }
        finally
        {
            _session.FinishSaving( saved && !IsDirty, IsDirty );
            _ownerExit.SaveFinished( completion );
            RefreshStatus( );
        }

        if ( _session.Save is SaveSession.Closing )
        {
            Close( );
        }

        return saved && !IsDirty;
    }

    /// <summary>Writes the documents the request is for; a complete save, one that leaves nothing unsaved, applies the saved language.</summary>
    private async Task<bool> SaveDocumentsAsync( SaveRequest request )
    {
        if ( _platform.WindowsPreview && request.Scope != SaveScope.Styles )
        {
            await WindowsSessionLocation.ValidateAsync( _session.Document, MonitorSettings.Discovery?.WindowsHeldSession, _platform.RequireSessionAvailable );
        }

        var (saved, partialSaveFile) = await _session.WriteAsync( request );
        _lastFileOperation = (null, partialSaveFile);

        if ( saved && !IsDirty )
        {
            ApplyLanguage( _languages.Resolve( _session.Document.Config.Ui.Language, _languageEnvironment ) );
        }

        return saved;
    }

    /// <summary>A close with unsaved edits asks first; asked while a save runs, the question shows once the save is done if anything is left.</summary>
    private void AskBeforeClosing( WindowClosingEventArgs args )
    {
        if ( _ownerExit.Exiting || !_session.HoldClose( IsDirty ) )
        {
            return;
        }

        args.Cancel = true;
        RefreshStatus( );
    }

    private void ContinueEditing( )
    {
        _session.ContinueEditing( );
        RefreshStatus( );
    }

    /// <summary>Closes without saving; while a save is being written it waits, as what it would discard may already be on its way to disk.</summary>
    private void DiscardAndClose( )
    {
        if ( _session.CloseWithoutSaving( ) )
        {
            Close( );
        }
    }

    /// <summary>While a save is written or the files are read, the pages and every action that saves, discards, reloads, resets or closes wait.</summary>
    private void ShowBusy( bool busy )
    {
        _sections.IsEnabled = !busy;
        _page.IsEnabled = !busy;
        _reload.IsEnabled = !busy;
        _conflict.IsEnabled = !busy;
        _stylesConflict.IsEnabled = !busy;
        _broken.IsEnabled = !busy;
        _stylesBroken.IsEnabled = !busy;
        _discardAndClose.IsEnabled = !busy;
        _saveAndClose.IsEnabled = !busy;
        _resetAll?.View.IsEnabled = !busy;
    }

    private void AddConflictChoices( WrapPanel panel, SaveScope scope )
    {
        var prefix = scope == SaveScope.Styles ? EditorNames.StylesConflict : EditorNames.Conflict;

        // discard
        var discard = Action( _text.Editor.DiscardAndReload );
        discard.Name = prefix + EditorNames.DiscardSuffix;
        discard.Click += async ( _, _ ) => await ReadAgainAsync( scope, discard: true );

        panel.Children.Add( discard );

        // overwrite
        var overwrite = Action( _text.Editor.Overwrite );
        overwrite.Name = prefix + EditorNames.ReplaceSuffix;
        overwrite.Click += async ( _, _ ) => await SaveAsync( new SaveRequest( scope, Overwrite: true ) );

        panel.Children.Add( overwrite );
    }
}
