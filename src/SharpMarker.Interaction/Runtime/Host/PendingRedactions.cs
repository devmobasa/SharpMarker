using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// Blur and pixelate redactions waiting for the desktop freeze that gives them pixels: each edit is queued with what it needs to publish later, rebased on
/// the scene as it is when the freeze arrives, and added as a secure redaction instead when the freeze fails or its page is gone.
/// </summary>
internal sealed class PendingRedactions( InteractionRuntime owner )
{
    private sealed record PendingRedaction(
        Scene Before,
        Scene After,
        string Label,
        PublicationIntent Intent,
        ImmutableArray<PasteAsset> Assets,
        ImmutableArray<ShapeId> Selection,
        ImmutableArray<ShapeId> Order,
        Action? OnPublished,
        OperationId? Operation );

    private readonly Queue<PendingRedaction> _pending = new( );

    private AppState State => owner.State;

    private UiText UiText => owner.UiText;

    internal Outcome Commit( RedactionShape shape ) =>
        owner.Publisher.Apply( SceneEdits.Add( State.Scene, [shape] ), "Redaction", intent: PublicationIntent.AdmittedContent );

    /// <summary>
    /// A blur or pixelate redaction drawn or changed over the live desktop needs pixels, so the desktop freezes first. A desktop
    /// already frozen, for the zoom or an earlier redaction, lends its pixels; a background change alone never freezes, and its
    /// blurs show their placeholder until the next freeze. Across several monitors every monitor freezes, each into a tile of its own, so a
    /// redaction on any of them, or across them, blurs the desktop beneath it.
    /// </summary>
    internal bool NeedsFreeze( Scene after )
    {
        // A question uses only its own capture. Send waits for those pixels even if a mark was made before they arrived.
        if ( owner.Publisher.Question is not null )
        {
            return false;
        }

        var redactions = DependentRedactions( after );

        return redactions.Count > 0 && !IsFrozenForRedaction( redactions );
    }

    /// <summary>
    /// The frozen desktop can lend its pixels to these blurs: they were read exactly, and across several monitors every monitor was frozen,
    /// not only the toolbar's as a zoom freezes it, or the user froze the toolbar's monitor alone and every blur lies on that monitor.
    /// </summary>
    private bool IsFrozenForRedaction( List<Shape> redactions )
    {
        if ( State.Viewport.Frozen is not { Verified: true } frozen )
        {
            return false;
        }

        if ( State.ViewCount == 1 || !frozen.Tiles.IsEmpty )
        {
            return true;
        }

        return State.Freeze.OfOneMonitor && redactions.TrueForAll( IsOnTheToolbarsMonitor );
    }

    /// <summary>The redaction lies wholly on the toolbar monitor's desktop, where its frozen pixels are.</summary>
    private bool IsOnTheToolbarsMonitor( Shape redaction ) => State.Viewport.DesktopArea.Encloses( State.Kinds.WorldBounds( redaction, State.ShapeContext ) );

    /// <summary>
    /// The asset of the toolbar's monitor, frozen on its own, when a blur reaches a live monitor: every monitor freezes now, while the
    /// toolbar's keeps the pixels it froze with, so its frozen moment does not jump to the present. None for any other freeze.
    /// </summary>
    private AssetId? KeptFrozenAsset( ) =>
        State is { Freeze.OfOneMonitor: true, Viewport.Frozen: { Verified: true, Tiles.IsEmpty: true } frozen } ? frozen.Asset : null;

    /// <summary>
    /// The blur and pixelate redactions the edit adds or changes over the live desktop, which read the pixels below them. An edit without
    /// one, as nearly every edit is, looks at nothing more; the others find each redaction's earlier self in the scene's index.
    /// </summary>
    private List<Shape> DependentRedactions( Scene after )
    {
        if ( !State.Session.Document.BackdropOf( after )
                 .IsLive ||
             !State.Backdrop.IsLive ||
             !HasVisualOnlyRedaction( after ) )
        {
            return [];
        }

        return after
            .Shapes.Where( shape => RedactionKind.VisualOnlyMode( shape ) is not null && IsAddedOrChanged( shape ) )
            .ToList( );
    }

    private static bool HasVisualOnlyRedaction( Scene scene )
    {
        foreach ( var shape in scene.Shapes )
        {
            if ( RedactionKind.VisualOnlyMode( shape ) is not null )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the scene before the edit lacks the shape or held another version of it; the index is the scene's before it changes.</summary>
    private bool IsAddedOrChanged( Shape shape ) => !State.Index.TryGet( shape.Id, out var original ) ||
                                                   !State
                                                       .Kinds.For( original! )
                                                       .Equivalent( original!, shape );

    internal Outcome Queue(
        Scene after, string label, PublicationIntent intent, ImmutableArray<PasteAsset> assets = default, ImmutableArray<ShapeId> selection = default,
        Action? onPublished = null )
    {
        if ( !State.Config.Capture.Enabled )
        {
            State.Notices.Tell( UiText.RuntimeNotices.DesktopCaptureDisabledUseSecure );

            return Outcome.Consumed;
        }

        var virtualScene = State.Scene;
        foreach ( var pending in _pending )
        {
            if ( pending.Before.Id == virtualScene.Id )
            {
                virtualScene = RebaseRedaction( pending, virtualScene ) ?? virtualScene;
            }
        }

        var existing = State
            .Scene.Shapes.Select( shape => shape.Id )
            .ToHashSet( );

        var order = virtualScene
            .Shapes.Select( shape => shape.Id )
            .Concat( after
                .Shapes.Where( shape => !existing.Contains( shape.Id ) )
                .Select( shape => shape.Id ) )
            .ToImmutableArray( );

        var admitted = intent == PublicationIntent.NewContent ? PublicationIntent.AdmittedContent : intent;
        _pending.Enqueue( new( State.Scene, after, label, admitted, assets.IsDefault ? [] : assets, selection, order, onPublished,
            owner.CompletingActivity ) );
        if ( owner.CompletingActivity is { } operation )
        {
            State.Operations.History.Change( operation, ActivityChange.AwaitingPublication );
        }

        if ( State.Operations.IsBusy( OperationSlot.RedactionFreeze ) )
        {
            State.Notices.Tell( UiText.RuntimeNotices.RedactionQueuedWhileTheDesktopFreezes );

            return Outcome.Consumed;
        }

        var admission = State.Operations.Admit( OperationSlot.RedactionFreeze, UiText.Operations );
        State.Notices.Tell( UiText.RuntimeNotices.FreezingDesktopForRedaction );

        var capture = new CaptureBackground( admission.Id, State.Scene.Id )
        {
            Redaction = true,
            EveryMonitor = State.ViewCount > 1,
            KeptAsset = KeptFrozenAsset( )
        };

        return Outcome.With( capture );
    }

    internal Outcome Complete( OperationCompletion<FrozenCaptured> completion )
    {
        var edits = _pending.ToArray( );
        completion.TryGetValue( out var frozen );
        if ( frozen is not { Background.Verified: true } captured || captured.Scene != State.Scene.Id || edits.Length == 0 )
        {
            return Fail( )
                .Combine( Outcome.With( new ReleaseOperationResult( completion ) ) );
        }

        var preparation = edits.Any( edit => !edit.Selection.IsDefault ) ? owner.CancelDocumentGesture( "Pasted objects arrived" ) : Outcome.Ignored;
        _pending.Clear( );

        var held = State.Viewport.Frozen;
        State.Freeze.Show( captured.Background );
        var published = false;
        var installed = Outcome.Consumed;
        foreach ( var edit in edits )
        {
            if ( edit.Before.Id != State.Scene.Id )
            {
                var refused = AddSecureFallback( edit );
                if ( refused is null )
                {
                    installed = installed.Combine( InstallPendingAssets( edit ) );
                    State.Notices.Tell( UiText.RuntimeNotices.RedactionAddedAsSecure );
                }
                else
                {
                    RejectPendingRedaction( edit, refused );
                }

                continue;
            }

            if ( RebaseRedaction( edit, State.Scene ) is not { } after )
            {
                var targetChanged = UiText.RuntimeNotices.RedactionCanceledBecauseItsTargetChanged;
                State.Notices.Tell( targetChanged );
                RejectPendingRedaction( edit, targetChanged );

                continue;
            }

            var candidate = State.Session with
            {
                Document = State.Session.Document with
                {
                    Assets = State.Session.Document.Assets.SetItems( edit.Assets.Select( asset =>
                        new KeyValuePair<AssetId, AssetInfo>( asset.Metadata.Id, asset.Metadata ) ) )
                }
            };

            var changed = HistoryEdits.Commit( candidate, after.Id, after, edit.Label, State.Kinds, cap: State.Config.Drawing.UndoLimit,
                at: State.Clock.UtcNow );
            if ( !changed.Success || ImageSceneEdits.BudgetRefusal( changed.Value, State.Kinds ) is { } )
            {
                var refusal = owner.Publisher.TellRefusal( changed.Refusal ?? EditRefusal.AssetLimit );
                RejectPendingRedaction( edit, refusal );

                continue;
            }

            var updated = WithRedactionTool( changed.Value, edit );
            if ( owner.Publisher.Publish( updated, edit.Intent, out var result ) )
            {
                published = true;
                installed = installed.Combine( InstallPendingAssets( edit ) );
                CompletePendingRedaction( edit );
            }
            else
            {
                RejectPendingRedaction( edit, owner.Publisher.PublishRefusal( result ) );
            }
        }

        // Only committed redactions own this freeze and supersede a zoom capture still on its way.
        ImmutableArray<OperationId> canceled = published ? State.Freeze.CancelCapture( ) : [];
        var cancels = canceled.Select( id => ( Effect ) new CancelOperation( id ) );
        if ( published )
        {
            owner.RegionPicking.YieldFreeze( );
            if ( !captured.Background.Tiles.IsEmpty )
            {
                // Every monitor is frozen now, each into its own tile, and the freeze follows the toolbar between them.
                State.Freeze.CoverEveryMonitor( );
            }
        }
        else
        {
            // No shown edit published: the previous view and any zoom capture stay, and these captured pixels go unused.
            State.Freeze.Show( held );

            return preparation.Combine( installed ).Combine( new( true, [new ReleaseOperationResult( completion ), .. cancels] ) );
        }

        // The frozen pixels stay while one of the freeze's holders keeps them, as a published blur over the live desktop or a zoom does;
        // otherwise the desktop is live again.
        State.Freeze.ReleaseUnheld( );
        if ( State.Viewport.Frozen is null )
        {
            return preparation.Combine( installed ).Combine( new( true, [new ReleaseOperationResult( completion ), .. cancels] ) );
        }

        State.Notices.Tell( UiText.RuntimeNotices.DesktopFrozenForBlur );

        var install = new InstallFrozenAsset( captured.Background.Asset, captured.Png, captured.Pixels ) { Tiles = captured.TilePixels };

        return preparation.Combine( installed ).Combine( new( true, [install, .. cancels] ) );
    }

    internal Outcome Fail( bool deliberate = false )
    {
        var edits = _pending.ToArray( );
        var preparation = edits.Any( edit => !edit.Selection.IsDefault ) ? owner.CancelDocumentGesture( "Pasted objects arrived" ) : Outcome.Ignored;
        _pending.Clear( );
        var canceled = State.Operations.Cancel( OperationSlot.RedactionFreeze );
        var added = false;
        var dropped = false;
        var installed = Outcome.Consumed;
        foreach ( var edit in edits )
        {
            var refusal = AddSecureFallback( edit );
            if ( refusal is null )
            {
                added = true;
                installed = installed.Combine( InstallPendingAssets( edit ) );
            }
            else
            {
                dropped = true;
                RejectPendingRedaction( edit, refusal );
            }
        }

        // One notice shows at a time. A redaction added as Secure is seen on the page, and one that was dropped is seen nowhere else.
        if ( added && !dropped )
        {
            State.Notices.Tell( deliberate ? UiText.RuntimeNotices.RedactionAddedAsSecure : UiText.RuntimeNotices.DesktopFreezeFailedRedactionAddedAsSecure );
        }

        return preparation.Combine( installed ).Combine( new( edits.Length > 0, [.. canceled.Select( id => ( Effect ) new CancelOperation( id ) )] ) );
    }

    private static Outcome InstallPendingAssets( PendingRedaction edit ) =>
        new( true, [.. edit.Assets.Select( asset => ( Effect ) new InstallImageAsset( asset.Metadata.Id, asset.Bytes ) )] );

    /// <summary>
    /// An edit that waited for a freeze is dropped; its operation fails for <paramref name="reason"/>, what was told, rather than for whatever
    /// notice shows.
    /// </summary>
    private void RejectPendingRedaction( PendingRedaction edit, string reason )
    {
        if ( edit.Operation is { } operation )
        {
            State.Operations.History.Change( operation, ActivityChange.Failed, reason );
            State
                .Surfaces.Items.OfType<ReviewSurface>( )
                .FirstOrDefault( )
                ?.Imported( operation, false, reason );
        }
    }

    /// <summary>Adds the redactions of an edit as Secure to its page, or tells why that was refused and returns the reason.</summary>
    private string? AddSecureFallback( PendingRedaction edit )
    {
        var target = State.Session.Document.Scenes.FirstOrDefault( scene => scene.Id == edit.Before.Id );
        if ( target is null || RebaseRedaction( edit, target ) is not { } after )
        {
            var targetChanged = UiText.RuntimeNotices.RedactionCanceledBecauseItsTargetChanged;
            State.Notices.Tell( targetChanged );

            return targetChanged;
        }

        var originals = edit.Before.Shapes.ToDictionary( shape => shape.Id );
        var changedIds = edit
            .After.Shapes.Where( shape => !originals.TryGetValue( shape.Id, out var before ) ||
                                          !State
                                              .Kinds.For( before )
                                              .Equivalent( before, shape ) )
            .Select( shape => shape.Id )
            .ToHashSet( );

        var backgroundChanged = edit.Before.Background != edit.After.Background;
        after = after with
        {
            Shapes = after
                .Shapes.Select( shape => changedIds.Contains( shape.Id ) || backgroundChanged ? RedactionKind.Secured( shape ) : shape )
                .ToImmutableArray( )
        };

        var candidate = State.Session with
        {
            Document = State.Session.Document with
            {
                Assets = State.Session.Document.Assets.SetItems(
                    edit.Assets.Select( asset => new KeyValuePair<AssetId, AssetInfo>( asset.Metadata.Id, asset.Metadata ) ) )
            }
        };

        var changed = HistoryEdits.Commit( candidate, after.Id, after, edit.Label, State.Kinds, cap: State.Config.Drawing.UndoLimit, at: State.Clock.UtcNow );
        if ( !changed.Success || ImageSceneEdits.BudgetRefusal( changed.Value, State.Kinds ) is not null )
        {
            return owner.Publisher.TellRefusal( changed.Refusal ?? EditRefusal.AssetLimit );
        }

        if ( !owner.Publisher.Publish( WithRedactionTool( changed.Value, edit ), edit.Intent, out var result ) )
        {
            return owner.Publisher.PublishRefusal( result );
        }

        CompletePendingRedaction( edit );

        return null;
    }

    private Session WithRedactionTool( Session session, PendingRedaction edit ) =>
        edit.Before.Id == State.Scene.Id && !edit.Selection.IsDefault ? session with { Tools = session.Tools with { CurrentTool = Tool.Select } } : session;

    private void CompletePendingRedaction( PendingRedaction edit )
    {
        if ( edit.Operation is { } operation )
        {
            State.Operations.History.Change( operation, ActivityChange.Done );
        }

        owner.Publisher.NoteDrawn( edit.Before, edit.After );
        if ( edit.Before.Id == State.Scene.Id && !edit.Selection.IsDefault )
        {
            owner.Publisher.Select( edit.Selection );
        }

        edit.OnPublished?.Invoke( );
    }

    private Scene? RebaseRedaction( PendingRedaction edit, Scene scene )
    {
        var before = edit.Before.Shapes.ToDictionary( shape => shape.Id );
        var after = edit.After.Shapes.ToDictionary( shape => shape.Id );
        var current = scene.Shapes.ToDictionary( shape => shape.Id );
        foreach ( var original in before.Values )
        {
            if ( !after.TryGetValue( original.Id, out var replacement ) ||
                 !State
                     .Kinds.For( original )
                     .Equivalent( original, replacement ) )
            {
                if ( !current.TryGetValue( original.Id, out var present ) ||
                     !State
                         .Kinds.For( original )
                         .Equivalent( original, present ) )
                {
                    return null;
                }

                current.Remove( original.Id );
                if ( replacement is not null )
                {
                    current.Add( replacement.Id, replacement );
                }
            }
        }

        var shapes = scene
            .Shapes.Where( shape => current.ContainsKey( shape.Id ) )
            .Select( shape => current[shape.Id] )
            .ToList( );

        foreach ( var added in edit.After.Shapes.Where( shape => !before.ContainsKey( shape.Id ) ) )
        {
            var position = 0;
            var ordinal = edit.Order.IndexOf( added.Id );
            for ( var index = ordinal - 1; index >= 0; index-- )
            {
                var predecessor = shapes.FindIndex( shape => shape.Id == edit.Order[index] );
                if ( predecessor >= 0 )
                {
                    position = predecessor + 1;

                    break;
                }
            }

            shapes.Insert( position, added );
        }

        return scene with { Background = edit.Before.Background == edit.After.Background ? scene.Background : edit.After.Background, Shapes = [.. shapes] };
    }
}
