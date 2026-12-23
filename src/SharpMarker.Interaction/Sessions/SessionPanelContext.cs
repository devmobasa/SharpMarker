using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Interaction.Sessions;

public sealed record RecentSessionItem( string Name, string Token, bool Missing = false )
{
    public Guid? Id { get; init; }
}

/// <summary>
/// What the owner tells the session panel. <paramref name="HomeName"/> names the session the overlay started with when it was chosen at
/// launch; null means the configured default session. <paramref name="AtHome"/> is whether that session is the active one.
/// </summary>
public sealed record SessionPanelInfo(
    string Name,
    DateTimeOffset? SavedAtUtc = null,
    long? AssetBytes = null,
    ImmutableArray<RecentSessionItem> Recent = default,
    bool FileOperationsAvailable = false,
    string? Conflict = null,
    string? HomeName = null,
    bool AtHome = true )
{
    public string? ActiveToken { get; init; }

    public DamagedSessionCopies DamagedCopies { get; init; } = DamagedSessionCopies.None;
}

/// <summary>
/// The panel's file actions. Home returns to the session the overlay started with, as Open would; Info inspects the saved file without
/// writing; Clear moves the active session aside to a recovery copy and continues in an empty one at the same path.
/// </summary>
public enum SessionFileAction
{
    New, Open, SaveAs, Rename, ForgetRecent, Sanitized, Home, Info, Clear, RemoveDamagedCopies, RestoreRecent
}

/// <summary>The removed entry's original facts and position; Undo never opens or edits its session file.</summary>
public sealed record RecentSessionRestore( Guid Id, string Name, string Path, DateTimeOffset CreatedUtc,
    DateTimeOffset? LastOpenedUtc, DateTimeOffset? LastSavedUtc, int Index )
{
    public Guid Revision { get; init; }
}

/// <summary>What a session's saved files hold, classified as <c>--session-info</c> classifies them.</summary>
public enum SavedFileState
{
    /// <summary>Neither the root nor its backup exists.</summary>
    NoFile,

    /// <summary>The root is readable.</summary>
    Saved,

    /// <summary>The root is missing or unreadable and only the backup can be read.</summary>
    BackupOnly,

    /// <summary>A root or backup exists, but neither can be read.</summary>
    Unreadable
}

/// <summary>
/// The active session's saved files as Info reports them, read without locks, recovery or writes. The counts and times come from the root
/// startup would open; <see cref="Reason"/> says, in the selected language, why the root could not be read.
/// </summary>
public sealed record SessionFileSummary( string Name, long? FileBytes, long? BackupBytes )
{
    public SavedFileState State { get; init; }

    /// <summary>For <see cref="SavedFileState.BackupOnly"/>, whether the root is missing rather than unreadable.</summary>
    public bool RootMissing { get; init; }

    public string Reason { get; init; } = "";

    /// <summary>Images the summary references whose files are absent; null when the image folder could not be inspected.</summary>
    public int? MissingImages { get; init; } = 0;

    public int Boards { get; init; }

    public int Pages { get; init; }

    public int Shapes { get; init; }

    public bool History { get; init; }

    public DateTimeOffset? SavedAtUtc { get; init; }

    public long? ImageBytes { get; init; } = 0;
}

/// <summary>Worker-facing request; Open with a null target asks for a file chooser. No panel touches a file.</summary>
public sealed record SessionFileRequest( OperationId Operation, SessionFileAction Action, string? Target, Session Snapshot )
    : OperationRequest<SessionFileResolved>( Operation )
{
    public RecentSessionRestore? RestoreRecent { get; init; }

    public override bool Choosing => Action == SessionFileAction.Open && Target is null;

    public Size2 Canvas { get; init; } = new( 1920, 1080 );

    /// <summary>False only for Save As recovery: copy the live snapshot without first writing the failed original.</summary>
    public bool SaveOriginal { get; init; } = true;

    /// <summary>Exactly the copies displayed by the confirmation, never a fresh deletion wildcard.</summary>
    public DamagedSessionCopies DamagedCopies { get; init; } = DamagedSessionCopies.None;
}

/// <summary>With Adopt and no Session, acknowledges a stored revision without replacing the live drawing or view.</summary>
public sealed record SessionFileResolved( Session? Session, bool Adopt, bool Success, string Notice )
{
    public WorkerNotice? FailureFeedback { get; init; }

    public RecentSessionRestore? Forgotten { get; init; }

    public string? RecoveryPath { get; init; }

    /// <summary>Whether the session is a new one, its pen as the configuration and the board it opens on give it.</summary>
    public bool Created { get; init; }
}

public sealed record SessionFileAccepted( OperationId Operation ) : Effect;

internal sealed class SessionPanelContext( InteractionRuntime owner )
{
    internal UiText UiText => owner.UiText;

    internal SessionPanelInfo Info { get; private set; } = new( "Untitled" );

    internal void Configure( SessionPanelInfo info )
    {
        if ( !info.DamagedCopies.NeedsAttention || info.DamagedCopies.SessionPath != Info.DamagedCopies.SessionPath )
        {
            CloseDamagedCopies( );
        }

        Info = info;
        DamagedSessionCopiesSurface.SynchronizeNotice( owner, this );
    }

    internal Rect2 FreeArea => owner.Widgets.FreeArea;

    internal int SceneCount => owner.State.Session.Document.Scenes.Length;

    internal bool SavingEnabled => owner.State.Config.Session.Save;

    internal ITextLayoutEngine TextLayout => owner.State.ShapeContext.TextLayout;

    internal Outcome ReviewDamagedCopies( ) => DamagedSessionCopiesSurface.Open( owner, this );

    internal void CloseDamagedCopies( ) => owner.State.Surfaces.Remove( new( SurfaceNames.DamagedSessionCopies ) );

    internal bool CanDeleteDamagedCopies( DamagedSessionCopies confirmed ) => SavingEnabled &&
        !confirmed.ReadFailed && !confirmed.Copies.IsDefaultOrEmpty && !Info.DamagedCopies.ReadFailed &&
        Info.DamagedCopies.SessionPath == confirmed.SessionPath && Availability.Available;

    internal Outcome DeleteDamagedCopies( DamagedSessionCopies confirmed )
    {
        if ( !CanDeleteDamagedCopies( confirmed ) )
        {
            return Outcome.Consumed;
        }

        CloseDamagedCopies( );

        return Request( SessionFileAction.RemoveDamagedCopies, confirmed: confirmed );
    }

    internal Outcome Save( ) => owner.Execute( CommandNames.SaveSession );

    internal void Close( ) => owner.State.Surfaces.Remove( new( SurfaceNames.Sessions ) );

    internal Availability Availability => AvailabilityFor( UiText );

    internal Availability AvailabilityFor( UiText text )
    {
        if ( owner.Publisher.Question is not null )
        {
            return new( RefusalReason.Busy, text.Capture.QuestionFinishFirst );
        }

        if ( owner.Onboarding.SessionBeforePractice is not null )
        {
            return new( RefusalReason.Busy, text.SessionActions.SkipTourFirst );
        }

        if ( !Info.FileOperationsAvailable )
        {
            return new( RefusalReason.InvalidValue, Info.Conflict ?? text.SessionActions.Unavailable );
        }

        return IsBusy( ) ? new( RefusalReason.Busy, text.SessionActions.FinishTheCurrentOperationFirst ) : Availability.Yes;
    }

    // A paste holds nothing, but it belongs to the session it was started in. A copy runs in the same slot and is waited for too.
    private bool IsBusy( ) => owner.State.Operations.IsBlocked( OperationSlot.SessionFile ) ||
        owner.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) || owner.Canvas.HasGesture || owner.Styles.Active is not null;

    private static bool ValidName( string name ) => name.Length is >= 1 and <= 64 &&
                                                    name.IndexOfAny( ['/', '\\', '\0'] ) < 0 &&
                                                    name is not (ConfigTokens.StorageNames.CurrentDirectory or LocalNames.ParentDirectory);

    internal Outcome Request( SessionFileAction action, string? target = null, DamagedSessionCopies? confirmed = null,
        bool saveOriginal = true, RecentSessionRestore? restoreRecent = null )
    {
        if ( owner.Onboarding.RefuseFileAction( ) )
        {
            return Outcome.Consumed;
        }

        if ( !Availability.Available )
        {
            owner.State.Notices.Tell( Availability.Text! );

            return Outcome.Consumed;
        }

        if ( target is null && action is SessionFileAction.New or SessionFileAction.SaveAs or SessionFileAction.Rename or SessionFileAction.Sanitized )
        {
            var present = action == SessionFileAction.Rename ? Info.Name : "";
            var session = new NameRequest( UiText.Prompt.SessionNameLabel, UiText.SessionActions.SessionNameEnterToConfirmEscapeToCancel, present )
            {
                Validate = ValidName,
                AcceptOutside = false
            };

            return owner.Chrome.OpenPrompt( LocalNames.SessionName, session, name => Request( action, name, saveOriginal: saveOriginal ) );
        }

        if ( target is not null &&
             action is SessionFileAction.New or SessionFileAction.SaveAs or SessionFileAction.Rename or SessionFileAction.Sanitized &&
             !ValidName( target ) )
        {
            owner.State.Notices.Tell( UiText.SessionActions.ValidNameHint );

            return Outcome.Consumed;
        }

        var preparation = owner.Text.FinishText( keep: true, exit: false );
        var admission = owner.State.Operations.Admit( OperationSlot.SessionFile, UiText.Operations, action == SessionFileAction.Open && target is null );
        if ( !admission.Accepted )
        {
            return Outcome.Consumed;
        }

        // The action saves or leaves the session as the snapshot has it, so a redaction still waiting for a frozen desktop is kept as Secure
        // first. A request refused above leaves it waiting.
        preparation = preparation.Combine( owner.Redactions.Fail( deliberate: true ) );

        owner.State.Surfaces.Push( new ProgressSurface( owner.Operations, OperationSlot.SessionFile ) );

        return preparation.Combine( Outcome.With( new SessionFileRequest( admission.Id, action, target, owner.PersistenceSnapshot )
        {
            Canvas = owner.State.Viewport.Size,
            RestoreRecent = restoreRecent,
            SaveOriginal = saveOriginal,
            DamagedCopies = confirmed ?? DamagedSessionCopies.None
        } ) );
    }
}

file static class LocalNames
{
    internal const string ParentDirectory = "..";

    internal const string SessionName = "session-name";
}
