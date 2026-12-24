using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    private (Point2 Anchor, string Identity, SceneId Scene, int Count)? _lastPaste;

    /// <summary>Where a paste goes, in the view of the screen it was asked from, even once the toolbar left it; read by that paste alone.</summary>
    private (OperationId Operation, PastePlacement Placement)? _pasteAt;

    private PastePlacement? PasteAt( OperationId operation ) => _pasteAt is { } at && at.Operation == operation ? at.Placement : null;

    internal Outcome StartShapeClipboard( ShapeClipboardCommand command )
    {
        if ( command.Action == ShapeClipboardAction.CopyAsMarkdown )
        {
            return MarkdownCopy.Start( State, UiText );
        }

        if ( command.Action is ShapeClipboardAction.Paste or ShapeClipboardAction.PasteAsNotes or ShapeClipboardAction.InsertImage &&
             !Publisher.AdmitNewShapes( 1 ) )
        {
            return Outcome.Consumed;
        }

        var admission = State.Operations.Admit( OperationSlot.ShapeClipboard, UiText.Operations, command.Choosing );
        if ( !admission.Accepted )
        {
            State.Notices.Tell( admission.Refusal ?? UiText.Operations.Finish );

            return Outcome.Consumed;
        }

        if ( command.Action == ShapeClipboardAction.InsertImage )
        {
            _pasteAt = (admission.Id, PastePlacement.Capture( State, Held, Canvas.Id ));
            State.Surfaces.Push( new ProgressSurface( Operations, OperationSlot.ShapeClipboard, static text => text.RuntimeNotices.ChooseAnImage ) );

            return Outcome.With( new InsertImageFile( admission.Id, State.Scene.Id ) );
        }

        if ( command.Action is ShapeClipboardAction.Paste or ShapeClipboardAction.PasteAsNotes )
        {
            _pasteAt = (admission.Id, PastePlacement.Capture( State, Held, Canvas.Id ));

            return Outcome.With( new ReadPaste( admission.Id, State.Scene.Id, command.Action == ShapeClipboardAction.PasteAsNotes ) );
        }

        var shapes = ClipboardSelection.Read( State );

        AwaitShapesFlash( admission.Id, shapes );

        return Outcome.With( new CopyShapes( admission.Id, State.Session, shapes, command.Action == ShapeClipboardAction.Cut,
            command.Action == ShapeClipboardAction.CopyAsImage ) );
    }

    internal Outcome DecodeObject( AssetId asset )
    {
        var admission = State.Operations.Admit( OperationSlot.ObjectDecode, UiText.Operations );

        return admission.Accepted ? Outcome.With( new DecodeObjectImage( admission.Id, asset, State.Session ) ) : Outcome.Consumed;
    }

    /// <summary>Pastes or reports a copy; a failure or notice, such as a copied image or a closed chooser, is told as it is.</summary>
    private Outcome CompleteShapeClipboard( OperationCompletion<ShapeClipboardResult> completion, OperationId operation )
    {
        State.Surfaces.Remove( OperationSpecs.For( OperationSlot.ShapeClipboard )
            .Surface );

        completion.TryGetValue( out var result );
        if ( result is PastedCanvasText text && text.Scene == State.Scene.Id )
        {
            var placement = PasteAt( operation ) ?? PastePlacement.Capture( State, Held, Canvas.Id );
            result = CanvasTextPaste.Prepare( text, State, placement, UiText.CommandPanel );
            if ( result is null )
            {
                return Outcome.With( new ReleaseOperationResult( completion ) );
            }
        }

        if ( result is PastedShapes pasted )
        {
            return CompletePaste( pasted, completion, operation );
        }

        if ( result is CopiedShapes copied )
        {
            var outcome = Outcome.Consumed;
            var skipped = "";
            if ( copied.Cut &&
                 copied.Scene == State.Scene.Id &&
                 copied.Shapes.All( original => State.Scene.Shapes.Any( current => current.Id == original.Id &&
                                                                                   State
                                                                                       .Kinds.For( current )
                                                                                       .Equivalent( current, original ) ) ) )
            {
                outcome = Publisher.Apply( SceneEdits.Remove( State.Scene, copied.Shapes.Select( shape => shape.Id ) ), "Cut" );
                if ( Publisher.WarnSkippedLocks( ) is { } warning )
                {
                    skipped = " · " + warning;
                }
            }

            var message = copied.SystemPublished ? UiText.RuntimeNotices.ShapesCopied : UiText.RuntimeNotices.CopiedInsideOnly;
            State.Notices.Tell( message + skipped );
            FlashCopiedShapes( operation );

            return outcome;
        }

        if ( IsSelectionImageCopied( completion ) )
        {
            FlashCopiedShapes( operation );
        }

        var failure = completion.Describe( UiText ) is { Length: > 0 } told ? told : UiText.RuntimeNotices.TheClipboardCouldNotBeUsed;
        State.Notices.Tell( failure );
        State
            .Surfaces.Items.OfType<ReviewSurface>( )
            .FirstOrDefault( )
            ?.Imported( operation, false, failure );

        return Outcome.With( new ReleaseOperationResult( completion ) );
    }

    private Outcome CompletePaste( PastedShapes pasted, OperationCompletion completion, OperationId operation )
    {
        var outcome = PasteShapes( pasted, operation, out var deferred, out var refusal );
        if ( !deferred )
        {
            State
                .Surfaces.Items.OfType<ReviewSurface>( )
                .FirstOrDefault( )
                ?.Imported( operation, refusal is null, refusal );
        }

        return outcome.Combine( Outcome.With( new ReleaseOperationResult( completion ) ) );
    }

    /// <summary>Pastes now, or once a freeze comes for a blur; <paramref name="refusal"/> is the reason told when nothing was pasted.</summary>
    private Outcome PasteShapes( PastedShapes pasted, OperationId operation, out bool deferred, out string? refusal )
    {
        deferred = false;
        refusal = null;

        if ( pasted.Scene != State.Scene.Id || pasted.Shapes.IsDefaultOrEmpty )
        {
            refusal = UiText.RuntimeNotices.PasteCanceledBecauseThePageChanged;
            Publisher.Refuse( refusal );

            return Outcome.Consumed;
        }

        var metadata = State.Session.Document.Assets.SetItems( pasted.Assets.Select( asset =>
            new KeyValuePair<AssetId, AssetInfo>( asset.Metadata.Id, asset.Metadata ) ) );

        var context = State.ShapeContext with { AssetMetadata = id => metadata.GetValueOrDefault( id ) };
        var bounds = State.Kinds.SelectionBounds( pasted.Shapes, context )!.Value;
        var placement = PasteAt( operation ) ?? PastePlacement.Middle( State.Viewport );
        var anchor = placement.Anchor;
        var count = _lastPaste is { } previous && previous.Anchor == anchor && previous.Identity == pasted.Identity && previous.Scene == State.Scene.Id
            ? previous.Count + 1
            : 0;

        var offset = placement.Offset( bounds, count, pasted.Placement );

        var edit = SceneEdits.Paste( State.Scene, pasted.Shapes, offset, State.Kinds );
        if ( !edit.Success )
        {
            refusal = Publisher.TellRefusal( edit.Refusal );

            return Outcome.Consumed;
        }

        var withAssets = State.Session with { Document = State.Session.Document with { Assets = metadata } };
        var history = HistoryEdits.Commit( withAssets, State.Scene.Id, edit.Value, pasted.Label, State.Kinds, cap: State.Config.Drawing.UndoLimit,
            at: State.Clock.UtcNow );
        if ( !history.Success )
        {
            refusal = Publisher.TellRefusal( history.Refusal );

            return Outcome.Consumed;
        }

        if ( ImageSceneEdits.BudgetRefusal( history.Value, State.Kinds ) is { } budget )
        {
            refusal = Publisher.TellRefusal( budget );

            return Outcome.Consumed;
        }

        var needsFreeze = Redactions.NeedsFreeze( edit.Value );
        if ( needsFreeze && !State.Config.Capture.Enabled )
        {
            refusal = UiText.RuntimeNotices.DesktopCaptureDisabledUseBlackOut;
            Publisher.Refuse( refusal );

            return Outcome.Consumed;
        }

        // An asynchronous paste can arrive after a drag began; its captured scene must not overwrite the inserted text on release.
        var preparation = CancelDocumentGesture( "Pasted objects arrived" );
        var old = State
            .Scene.Shapes.Select( shape => shape.Id )
            .ToHashSet( );

        if ( needsFreeze )
        {
            deferred = true;
            var pending = Redactions.Queue( edit.Value, pasted.Label, PublicationIntent.AdmittedContent, pasted.Assets, [
                .. edit
                    .Value.Shapes.Where( shape => !old.Contains( shape.Id ) )
                    .Select( shape => shape.Id )
            ], onPublished: ( ) => CompleteDeferredPaste( pasted, anchor, count, operation ) );

            return preparation.Combine( pending );
        }

        var before = State.Scene;
        var selecting = history.Value with { Tools = history.Value.Tools with { CurrentTool = Tool.Select } };
        if ( !Publisher.Publish( selecting, PublicationIntent.AdmittedContent, out var published ) )
        {
            refusal = Publisher.PublishRefusal( published );

            return preparation;
        }

        Publisher.NoteDrawn( before, State.Scene );
        Publisher.Select( State
            .Scene.Shapes.Where( shape => !old.Contains( shape.Id ) )
            .Select( shape => shape.Id ) );

        _lastPaste = (anchor, pasted.Identity, State.Scene.Id, count);
        if ( pasted.Origin == PasteOrigin.Clipboard )
        {
            State.Notices.Tell( UiText.RuntimeNotices.Pasted( pasted.Shapes.Length ) );
        }

        return preparation.Combine( new( true, [.. pasted.Assets.Select( asset => ( Effect ) new InstallImageAsset( asset.Metadata.Id, asset.Bytes ) )] ) );
    }

    private void CompleteDeferredPaste( PastedShapes pasted, Point2 anchor, int count, OperationId operation )
    {
        if ( State.Scene.Id == pasted.Scene )
        {
            _lastPaste = (anchor, pasted.Identity, pasted.Scene, count);
            if ( pasted.Origin == PasteOrigin.Clipboard )
            {
                State.Notices.Tell( UiText.RuntimeNotices.Pasted( pasted.Shapes.Length ) );
            }
        }

        State
            .Surfaces.Items.OfType<ReviewSurface>( )
            .FirstOrDefault( )
            ?.Imported( operation, inserted: true, text: null );
    }
}
