using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// The edit-to-publish pipeline: an edit becomes a history step, is admitted, waits for a desktop freeze when a blur needs one, and is
/// published. What a publication touches follows it here: the selection, the tour's goals, a replay it retires, a held eraser's tool and
/// a freeze nothing holds any more.
/// </summary>
internal sealed class DocumentPublisher( InteractionRuntime owner )
{
    internal ScreenQuestion? Question { get; private set; }

    internal void SetQuestion( ScreenQuestion? question ) => Question = question;

    /// <summary>A reload also reaches the drawing that a question or the tour's practice board has set aside, which comes back later.</summary>
    internal void ReloadSetAsideDrawing( AppConfig previous, AppConfig config )
    {
        Question?.ReloadSettings( previous, config );
        owner.Onboarding.ReloadDrawingBeforePractice( previous.Drawing, config.Drawing );
    }

    private AppState State => owner.State;

    private UiText UiText => owner.UiText;

    internal Outcome CommitScene(
        Scene after, string label, string? squash = null, bool warnSkippedLocks = false, PublicationIntent intent = PublicationIntent.Edit )
        => CommitScene( after, label, out _, squash, warnSkippedLocks, intent );

    private Outcome CommitScene(
        Scene after, string label, out bool published, string? squash, bool warnSkippedLocks, PublicationIntent intent, Action? onPublished = null )
    {
        published = false;
        after = Connectors.Reconcile( State.Scene, after, State.Kinds, State.ShapeContext );
        State.PreviewSlot.Revoke( );
        var before = State.Scene;
        var result = HistoryEdits.Commit( State.Session, State.Scene.Id, after, label, State.Kinds, squash, State.Config.Drawing.UndoLimit,
            State.Clock.UtcNow );
        if ( result.Success )
        {
            if ( !AdmitPublication( result.Value, intent ) )
            {
                return Outcome.Consumed;
            }

            if ( owner.Redactions.NeedsFreeze( after ) )
            {
                return owner.Redactions.Queue( after, label, intent, onPublished: onPublished );
            }

            if ( !Publish( result.Value, intent ) )
            {
                return Outcome.Consumed;
            }

            published = true;
            NoteDrawn( before, after );
            PruneSelection( );
            onPublished?.Invoke( );
            if ( warnSkippedLocks )
            {
                WarnSkippedLocks( );
            }
        }
        else if ( result.Refusal is not EditRefusal.NoChange )
        {
            TellRefusal( result.Refusal );
        }

        return Outcome.Consumed;
    }

    /// <summary>
    /// A shape added to the drawing, however it got there, meets the tour's Draw goal; a shape whose colour or size changed, however it
    /// changed, as by a style preset or an edit that waited for a freeze, meets Colour or Size.
    /// </summary>
    internal void NoteDrawn( Scene before, Scene after )
    {
        if ( after.Shapes.Length > before.Shapes.Length )
        {
            owner.Onboarding.Meet( TourGoal.Draw );
        }

        if ( !owner.Onboarding.Touring || owner.Onboarding.Met( TourGoal.Color ) && owner.Onboarding.Met( TourGoal.Size ) )
        {
            return;
        }

        var earlier = before
            .Shapes.DistinctBy( shape => shape.Id )
            .ToDictionary( shape => shape.Id );

        foreach ( var shape in after.Shapes )
        {
            if ( earlier.TryGetValue( shape.Id, out var was ) && !ReferenceEquals( was, shape ) )
            {
                Restyled( was, shape );
            }
        }
    }

    /// <summary>Each property of a shape that changed, which the tour counts as a colour or a size when it is one.</summary>
    internal void Restyled( Shape was, Shape shape )
    {
        var old = State
            .Kinds.For( was )
            .Properties( was )
            .Fields.DistinctBy( field => field.Id )
            .ToDictionary( field => field.Id, field => field.Value );

        foreach ( var field in State
                     .Kinds.For( shape )
                     .Properties( shape )
                     .Fields )
        {
            if ( old.TryGetValue( field.Id, out var value ) && value != field.Value )
            {
                owner.Onboarding.Styled( field.Id.Value );
            }
        }
    }

    /// <summary>Tells how many selected objects a change left alone because they are locked, and returns what it told; null when none.</summary>
    internal string? WarnSkippedLocks( )
    {
        var protectedGroups = State
            .Scene.Shapes.Where( shape => shape is { Locked: true, Group: not null } )
            .Select( shape => shape.Group )
            .ToHashSet( );

        var skipped = State.Scene.Shapes.Count( shape => State.Selection.Contains( shape.Id ) && (shape.Locked || protectedGroups.Contains( shape.Group )) );
        if ( skipped == 0 )
        {
            return null;
        }

        var warning = UiText.RuntimeNotices.SkippedLockedObjectS( skipped );
        State.Notices.Tell( warning );

        return warning;
    }

    /// <summary>
    /// Leaves out of the selection what the scene no longer holds, looked up in the scene's index. A selection the change kept whole stays the
    /// same array, so what remembers it does not count it as changed; nothing selected looks nothing up.
    /// </summary>
    internal void PruneSelection( )
    {
        if ( !State.Selection.IsEmpty && !IsWholeInScene( State.Selection ) )
        {
            State.Selection = [.. State.Selection.Where( IsInScene )];
        }

        if ( State.Primary is { } primary && !IsInScene( primary ) )
        {
            State.Primary = State.Selection.IsEmpty ? null : State.Selection[^1];
        }
    }

    private bool IsInScene( ShapeId id ) => State.Index.TryGet( id, out _ );

    private bool IsWholeInScene( ImmutableArray<ShapeId> ids )
    {
        foreach ( var id in ids )
        {
            if ( !IsInScene( id ) )
            {
                return false;
            }
        }

        return true;
    }

    internal void Select( IEnumerable<ShapeId> ids, ShapeId? primary = null )
    {
        State.Selection = State.Index.ExpandGroups( ids );
        State.Primary = primary is { } selected && State.Selection.Contains( selected ) ? selected : State.Selection.IsEmpty ? null : State.Selection[^1];
    }

    /// <summary>Targets one image only while Retry builds its load request, preserving the user's selection and primary.</summary>
    internal Outcome RetryImageObject( ShapeId id )
    {
        var selection = State.Selection;
        var primary = State.Primary;

        State.Selection = [id];
        State.Primary = id;

        try
        {
            return owner.Execute( CommandNames.RetryImageObject );
        }
        finally
        {
            State.Selection = selection;
            State.Primary = primary;
        }
    }

    internal Outcome Apply(
        EditResult<Scene> result, string label, string? squash = null, bool warnSkippedLocks = false, PublicationIntent intent = PublicationIntent.Edit )
        => Apply( result, label, out _, squash, warnSkippedLocks, intent );

    internal Outcome Apply(
        EditResult<Scene> result, string label, out bool published, string? squash = null, bool warnSkippedLocks = false,
        PublicationIntent intent = PublicationIntent.Edit, Action? onPublished = null )
    {
        published = false;
        if ( !result.Success )
        {
            if ( result.Refusal != EditRefusal.NoChange )
            {
                TellRefusal( result.Refusal );
            }

            return Outcome.Consumed;
        }

        return CommitScene( result.Value, label, out published, squash, warnSkippedLocks, intent, onPublished );
    }

    /// <summary>Tells why a change was refused, as <see cref="Refuse"/> does, and returns that reason.</summary>
    internal string TellRefusal( EditRefusal? refusal )
    {
        var reason = RefusalText( refusal );
        if ( refusal == EditRefusal.AssetBudget )
        {
            owner.Offer( ResultNames.ImageBudget, reason, owner.CommandButton( UiText.Decisions.OpenSessions, CommandNames.OpenSessionPanel ) );
            FailPublicationActivity( reason );
        }
        else
        {
            Refuse( reason );
        }

        return reason;
    }

    /// <summary>
    /// Tells <paramref name="reason"/> and fails the activity of a completion being dispatched with it. The row gets the reason itself, not
    /// the notice board's text, which a recording leaves untold.
    /// </summary>
    internal void Refuse( string reason )
    {
        State.Notices.Tell( reason );
        FailPublicationActivity( reason );
    }

    internal Outcome RefuseInvalidProperty( )
    {
        TellRefusal( EditRefusal.InvalidValue );

        return Outcome.Refused( new CommandRefusalNotice( static text => text.RuntimeNotices.SelectionCannotChangeInCurrentState ) );
    }

    private void RefuseShapeLimit( )
    {
        owner.Results.Settings( ShapeLimitReached, ConfiguratorFieldTarget.ShapeLimit );
        FailPublicationActivity( ShapeLimitReached );
    }

    private string RefusalText( EditRefusal? refusal ) => refusal switch
    {
        EditRefusal.AllLocked => UiText.RuntimeNotices.TheSelectionIsLocked,
        EditRefusal.NoSelection or EditRefusal.MissingTarget => UiText.RuntimeNotices.SelectAnObjectFirst,
        EditRefusal.NeedTwoObjects => UiText.RuntimeNotices.SelectAtLeastTwoObjects,
        EditRefusal.AlreadyGrouped => UiText.RuntimeNotices.TheSelectionIsAlreadyGrouped,
        EditRefusal.NoDrawings => UiText.RuntimeNotices.NoDrawingsToClear,
        EditRefusal.AssetLimit => UiText.RuntimeNotices.ImageLimitReached,
        EditRefusal.AssetBudget => UiText.RuntimeNotices.ImageStorageBudgetFull,
        EditRefusal.NoDrawingsWithImage => UiText.RuntimeNotices.NoDrawingsToClearThePageImageStays,
        EditRefusal.NoHistory => UiText.RuntimeNotices.NothingToUndo,
        EditRefusal.LastScene => UiText.RuntimeNotices.TheLastPageCannotBeDeleted,
        EditRefusal.SceneLimit => UiText.RuntimeNotices.PageLimitOfReached( DocumentEdits.SceneLimit ),
        EditRefusal.BoardLimit => UiText.RuntimeNotices.BoardLimitOfReached( State.Config.Boards.MaxCount ),
        EditRefusal.NoDeletedScene => UiText.RuntimeNotices.NoDeletedPage,
        EditRefusal.NoChange => UiText.RuntimeNotices.NoChange,
        _ => UiText.RuntimeNotices.SelectionCannotChangeInCurrentState
    };

    internal bool Publish( Session candidate, PublicationIntent intent = PublicationIntent.Edit ) => Publish( candidate, intent, out _ );

    internal bool PublishPractice( Session candidate ) => Publish( candidate, PublicationIntent.Edit, out _, recordPageDeparture: false );

    /// <summary>Publishes a candidate and what follows it, or tells why it was refused and gives that reason in <paramref name="result"/>.</summary>
    internal bool Publish( Session candidate, PublicationIntent intent, out PublishResult result, bool recordPageDeparture = true )
    {
        var previousTool = State.Session.Tools.CurrentTool;
        var page = State.Scene;
        candidate = KeepLockedTool( candidate );
        result = State.Publish( candidate, intent );
        if ( result == PublishResult.Published )
        {
            var question = Question;
            if ( question is null )
            {
                if ( recordPageDeparture && owner.Onboarding.SessionBeforePractice is null )
                {
                    owner.PaletteHistory.NotePageLeft( page.Id );
                }
            }
            else if ( !ReferenceEquals( page, State.Scene ) )
            {
                question.RememberMarks( State.Scene );
            }

            owner.TemporaryEraser.ObserveToolChange( previousTool, candidate.Tools.CurrentTool );
            owner.Canvas.CancelStalePolygonDraft( );
            EndEditsBuiltOn( page );
            owner.Styles.CheckFonts( );

            // An edit retires a replay immediately. The one-way playbacks publish their own history steps and keep running.
            if ( owner.Playback.Replay is not null && !ReferenceEquals( State.Replay?.Source, State.Scene ) )
            {
                owner.Playback.Stop( );
            }

            State.Freeze.ReleaseUnheld( );

            return true;
        }

        if ( result == PublishResult.ShapeLimit )
        {
            RefuseShapeLimit( );
        }
        else
        {
            Refuse( PublishRefusal( result ) );
        }

        return false;
    }

    /// <summary>What a refused publication tells.</summary>
    internal string PublishRefusal( PublishResult result ) =>
        result == PublishResult.ShapeLimit ? ShapeLimitReached : UiText.RuntimeNotices.ChangeExceedsEditingLimits;

    private string ShapeLimitReached => UiText.RuntimeNotices.ShapesPerPageLimitReached( State.Config.Session.MaxShapesPerPage );

    /// <summary>
    /// Presenter mode's lock keeps the tool through every change of the session, whatever made it: a paste that would pick Select, finished
    /// text that would go back to the Pen, an undone step or an opened session. Everything else in the change goes through, and so does a held
    /// eraser bringing back the tool it stood in for.
    /// </summary>
    private Session KeepLockedTool( Session candidate )
    {
        var tool = State.Session.Tools.CurrentTool;
        if ( !State.PresenterToolLocked || owner.TemporaryEraser.Restoring || candidate.Tools.CurrentTool == tool )
        {
            return candidate;
        }

        return candidate with { Tools = candidate.Tools with { CurrentTool = tool } };
    }

    /// <summary>Checks an addition before it starts; already admitted drafts in the baseline do not need admission again.</summary>
    internal bool AdmitPublication( Session candidate, PublicationIntent intent, Session? before = null )
    {
        if ( intent != PublicationIntent.NewContent )
        {
            return true;
        }

        if ( State.ExceedsShapeLimit( candidate, before ) )
        {
            RefuseShapeLimit( );

            return false;
        }

        if ( !State.Admits( candidate ) )
        {
            Refuse( UiText.RuntimeNotices.ChangeExceedsEditingLimits );

            return false;
        }

        return true;
    }

    /// <summary>A new drawing or editor must fit before its press clears selection or starts text input.</summary>
    internal bool AdmitNewShapes( int count )
    {
        if ( !CanAdmitNewShapes( count ) )
        {
            RefuseShapeLimit( );

            return false;
        }

        return true;
    }

    internal bool CanAdmitNewShapes( int count ) => count <= State.Config.Session.MaxShapesPerPage - State.Scene.Shapes.Length;

    /// <summary>A publication refused while a completion is dispatched fails that operation's activity row for <paramref name="reason"/>.</summary>
    private void FailPublicationActivity( string reason )
    {
        if ( owner.CompletingActivity is { } operation )
        {
            State.Operations.History.Change( operation, ActivityChange.PublicationRefused, reason );
        }
    }

    /// <summary>
    /// A publication replaced <paramref name="page"/>. A canvas edit held on it and a style preview of its selection are built on that page
    /// and would commit it back over the publication, as a held stroke would over a blur that arrived meanwhile. They end, as a freeform
    /// polygon draft does, and the rest of the press does nothing. A gesture's own release publishes after the gesture has ended.
    /// </summary>
    private void EndEditsBuiltOn( Scene page )
    {
        if ( ReferenceEquals( page, State.Scene ) )
        {
            return;
        }

        if ( owner.Styles.Active is { Target: StyleTarget.Selection } style )
        {
            style.Cancel( );
        }

        if ( !owner.Canvas.HoldsEdit )
        {
            return;
        }

        if ( owner.Router.Captured == owner.Canvas.Id )
        {
            owner.Router.CancelCapture( LocalNames.PageReplaced );
        }
        else
        {
            owner.Canvas.CancelEdit( );
        }
    }
}

file static class LocalNames
{
    /// <summary>Why a held canvas edit ends, for the surface that held the pointer.</summary>
    internal const string PageReplaced = "Page replaced under the edit";
}
