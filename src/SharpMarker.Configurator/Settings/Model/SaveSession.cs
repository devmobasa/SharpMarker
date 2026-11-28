namespace SharpMarker.Configurator.Model;

/// <summary>Which of the two documents an action on the save bar is for.</summary>
internal enum SaveScope
{
    /// <summary>The edited documents: each is written only when it has unsaved edits.</summary>
    Both,

    /// <summary>The settings file alone, as the choices of its conflict and broken-file notices act.</summary>
    Config,

    /// <summary>The style library alone, as the choices of its conflict and broken-file notices act.</summary>
    Styles
}

/// <summary>What a save does: whether the window closes once everything is saved, which documents it writes, and how it treats the files.</summary>
internal sealed record SaveRequest( SaveScope Scope = SaveScope.Both, bool Close = false, bool Overwrite = false, bool ReplaceBrokenFile = false );

/// <summary>
/// The save bar's own lifecycle. Whether each document is unsaved, in conflict or broken stays with the documents; this says whether the
/// window is editing, asking whether to close with unsaved edits, saving, reading the files again, or closing, and every save, reload and
/// discard goes through it. <see cref="After"/> is the only way to another state.
/// </summary>
internal abstract record SaveSession
{
    private SaveSession( )
    {
    }

    /// <summary>Whether a save is being written now, which a close waits for.</summary>
    internal bool IsSaving => this is Saving;

    /// <summary>Whether a save is being written or the files are read again now; nothing else may save, discard or reload until it finishes.</summary>
    internal bool IsBusy => this is Saving or Reading;

    /// <summary>
    /// Whether the close question shows: asked, or a save or a read started from it, or a close asked for while one runs, is running.
    /// </summary>
    internal bool IsAskingToClose => this is AskingToClose or Saving { FromClosePrompt: true } or Reading { FromClosePrompt: true };

    /// <summary>Editing, with nothing asked.</summary>
    internal sealed record Editing : SaveSession;

    /// <summary>A close was asked for with unsaved edits; the notice asks whether to save, discard or keep editing.</summary>
    internal sealed record AskingToClose : SaveSession;

    /// <summary>
    /// A save is being written; <paramref name="Focus"/> names the control to focus again if the save rebuilds the window, and
    /// <paramref name="CloseAfter"/> says a close was asked for while it is written, so the window closes once it completes.
    /// </summary>
    internal sealed record Saving( SaveRequest Request, string? Focus, bool FromClosePrompt, bool CloseAfter ) : SaveSession
    {
        /// <summary>Whether the window closes once this save completes: Save and close asked for it, or a close came while it ran.</summary>
        internal bool ClosesOnceComplete => Request.Close || CloseAfter;
    }

    /// <summary>
    /// A reload or a discard reads the files again; <paramref name="FromClosePrompt"/> says the close question shows, and shows again after
    /// the read until a refresh finds nothing unsaved.
    /// </summary>
    internal sealed record Reading( bool FromClosePrompt ) : SaveSession;

    /// <summary>The window is closing; nothing is asked or saved again.</summary>
    internal sealed record Closing : SaveSession;

    /// <summary>
    /// The state an event leads to. A save starts only while editing or asking, and the close question it started from shows again after
    /// it if anything is left. A close asked for while a save is written waits for it and is honoured: the window closes once the save
    /// completes, and with something unsaved the question shows now and again after the save if anything is left. Continuing to edit takes
    /// the question and the close back, closing without saving waits for a save that runs, and once nothing is unsaved the question is taken
    /// back. A reload or a discard reads only while editing or asking, and nothing saves, reads or closes without saving until it is read;
    /// a close asked for meanwhile with something unsaved asks. Every other pair leaves the state as it is.
    /// </summary>
    internal SaveSession After( SaveSessionEvent change ) => (this, change) switch
    {
        (Editing or AskingToClose, SaveSessionEvent.SaveStarted started ) =>
            new Saving( started.Request, started.Focus, this is AskingToClose, CloseAfter: false ),
        (Saving saving, SaveSessionEvent.SaveFinished finished ) => Finished( saving, finished ),
        (Editing or AskingToClose, SaveSessionEvent.ReadStarted ) => new Reading( this is AskingToClose ),
        (Reading { FromClosePrompt: true }, SaveSessionEvent.ReadFinished ) => new AskingToClose( ),
        (Reading, SaveSessionEvent.ReadFinished ) => new Editing( ),
        (Saving saving, SaveSessionEvent.CloseAsked { Dirty: true } ) => saving with { FromClosePrompt = true, CloseAfter = true },
        (Saving saving, SaveSessionEvent.CloseAsked ) => saving with { CloseAfter = true },
        (Reading reading, SaveSessionEvent.CloseAsked { Dirty: true } ) => reading with { FromClosePrompt = true },
        (Editing or AskingToClose, SaveSessionEvent.CloseAsked { Dirty: true } ) => new AskingToClose( ),
        (Saving saving, SaveSessionEvent.KeepEditing ) => saving with { FromClosePrompt = false, CloseAfter = false },
        (Reading reading, SaveSessionEvent.KeepEditing ) => reading with { FromClosePrompt = false },
        (Editing or AskingToClose, SaveSessionEvent.KeepEditing ) => new Editing( ),
        (Editing or AskingToClose, SaveSessionEvent.CloseWithoutSaving ) => new Closing( ),
        (AskingToClose, SaveSessionEvent.NothingUnsaved ) => new Editing( ),
        _ => this
    };

    /// <summary>
    /// Where a finished save leaves the window: closing when it was asked to close and left nothing unsaved, back at the close question
    /// when that showed and something is still unsaved, and editing otherwise, which takes back a question nothing is left to ask.
    /// </summary>
    private static SaveSession Finished( Saving saving, SaveSessionEvent.SaveFinished finished )
    {
        if ( saving.ClosesOnceComplete && finished.Complete )
        {
            return new Closing( );
        }

        return saving.FromClosePrompt && finished.Dirty ? new AskingToClose( ) : new Editing( );
    }
}

/// <summary>What changes the save bar's lifecycle; <see cref="SaveSession.After"/> says where each leads.</summary>
internal abstract record SaveSessionEvent
{
    private SaveSessionEvent( )
    {
    }

    /// <summary>A save of <paramref name="Request"/> starts; <paramref name="Focus"/> names the control focused when it was asked for.</summary>
    internal sealed record SaveStarted( SaveRequest Request, string? Focus ) : SaveSessionEvent;

    /// <summary>
    /// The save that runs has finished: <paramref name="Complete"/> when it wrote everything it was asked to and left nothing unsaved, and
    /// <paramref name="Dirty"/> when something is still unsaved.
    /// </summary>
    internal sealed record SaveFinished( bool Complete, bool Dirty ) : SaveSessionEvent;

    /// <summary>Reload, Discard or a notice's "Discard and reload" starts reading the files again.</summary>
    internal sealed record ReadStarted : SaveSessionEvent;

    /// <summary>The files have been read again, whether or not either document took new text.</summary>
    internal sealed record ReadFinished : SaveSessionEvent;

    /// <summary>The window was asked to close, with something unsaved when <paramref name="Dirty"/>.</summary>
    internal sealed record CloseAsked( bool Dirty ) : SaveSessionEvent;

    /// <summary>"Continue editing" took the close question back.</summary>
    internal sealed record KeepEditing : SaveSessionEvent;

    /// <summary>"Discard and close" asked to close without saving.</summary>
    internal sealed record CloseWithoutSaving : SaveSessionEvent;

    /// <summary>A refresh found nothing unsaved, as after a discard or a reload.</summary>
    internal sealed record NothingUnsaved : SaveSessionEvent;
}
