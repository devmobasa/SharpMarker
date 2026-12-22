using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Owner-thread completion of operations. Each slot has one handler for the payload type its table row declares.</summary>
internal sealed partial class InteractionRuntime
{
    internal Outcome CancelDocumentGesture( string reason ) =>
        EndInProgress( InProgress.StylePreview | InProgress.PolygonDraft | InProgress.ImageCrop | InProgress.Capture, reason );

    /// <summary>
    /// A retired identity is stale and its payload is released. A live identity's payload must be the type its slot declares;
    /// any other payload is refused through an effect that logs and disposes it, and the slot then completes as a failure so
    /// its progress surface, fallbacks and cursor still settle.
    /// </summary>
    private Outcome Complete( OperationId operation, OperationCompletion completion )
    {
        if ( !State.Operations.Retire( operation, out var retired ) || retired is not { } slot )
        {
            return CompleteStale( operation, retired, completion );
        }

        var spec = OperationSpecs.For( slot );
        if ( spec.Accepts( completion ) )
        {
            return FinishActivity( slot, completion, operation );
        }

        var refused = Outcome.With( new RefusedOperationResult( operation, slot, completion ) );

        return refused.Combine( FinishActivity( slot, spec.Failed( UiText.RuntimeNotices.OperationFailed ), operation ) );
    }

    private Outcome CompleteStale( OperationId operation, OperationSlot? slot, OperationCompletion completion )
    {
        if ( slot is not { } known )
        {
            return Outcome.With( new ReleaseOperationResult( completion ) );
        }

        var spec = OperationSpecs.For( known );
        var accepted = spec.Accepts( completion );
        if ( accepted )
        {
            StaleOperationFeedback.Deliver( State, UiText, operation, known, completion );
        }

        if ( !State.Operations.IsBusy( known ) )
        {
            State.Surfaces.Remove( spec.Surface );
        }

        return accepted ? Outcome.With( new ReleaseOperationResult( completion ) ) : Outcome.With( new RefusedOperationResult( operation, known, completion ) );
    }

    private Outcome Dispatch( OperationSlot slot, OperationCompletion completion, OperationId operation ) => slot switch
    {
        OperationSlot.RedactionFreeze => Redactions.Complete( completion.As<FrozenCaptured>( ) ),
        OperationSlot.TextPaste => ClipboardCompletions.TextPaste( State, UiText, Text, operation, completion.As<TextPaste>( ) ),
        OperationSlot.TextCopy => ClipboardCompletions.TextCopy( State, UiText, Text, completion.As<TextCopied>( ) ),
        OperationSlot.ObjectDecode => CompleteObjectDecode( completion.As<ObjectPixelsReady>( ) ),
        OperationSlot.ShapeClipboard => CompleteShapeClipboard( completion.As<ShapeClipboardResult>( ), operation ),
        OperationSlot.BackgroundDecode => CompleteBackgroundDecode( completion.As<BackgroundDecodeResult>( ) ),
        OperationSlot.SessionFile => CompleteSessionFile( completion.As<SessionFileResolved>( ), operation ),
        OperationSlot.Review => CompleteReview( completion.As<ReviewImage>( ) ),
        OperationSlot.ReviewDelivery => CompleteReviewDelivery( completion.As<OperationMessage>( ), operation ),
        OperationSlot.ReviewCut => CompleteReviewCuts( completion.As<ReviewImage>( ), operation ),
        OperationSlot.ColorSample => CompleteColorSample( completion.As<Rgba>( ) ),
        OperationSlot.ColorPaste => ClipboardCompletions.ColorPaste( State, UiText, completion.As<string>( ) ),
        OperationSlot.Import => CompleteImport( completion.As<ImportedImage>( ) ),
        OperationSlot.PdfImport => CompletePdfImport( completion.As<ImportedPdf>( ) ),
        OperationSlot.RecordingStart => CompleteRecordingStart( completion.As<RecordingBegun>( ) ),
        OperationSlot.RecordingFinish => CompleteRecordingFinish( completion.As<OperationMessage>( ), operation ),
        OperationSlot.ZoomFreeze => State.Freeze.Complete( this, completion.As<FrozenCaptured>( ) ),
        OperationSlot.TextRecognition => CompleteTextRecognition( completion.As<TextRecognized>( ), operation ),
        OperationSlot.TrayLink => CompleteTrayLink( completion.As<OperationMessage>( ), operation ),
        _ => CompleteMessage( slot, completion.As<OperationMessage>( ), operation )
    };

    /// <summary>
    /// The tray reports how its link opened in its own words, on the overlay while it is shown and as a desktop notification while hidden,
    /// so nothing is told here.
    /// </summary>
    private Outcome CompleteTrayLink( OperationCompletion<OperationMessage> completion, OperationId operation )
    {
        State.Surfaces.Remove( OperationSpecs.For( OperationSlot.TrayLink )
            .Surface );

        return Outcome.With( new TrayLinkFinished( operation, completion ) );
    }

    /// <summary>A failure or notice in place of a slot's payload: tell it, close the slot's progress and release the completion.</summary>
    private Outcome Fallback( OperationSlot slot, OperationCompletion completion )
    {
        State.Notices.Tell( completion.Describe( UiText ) );
        State.Surfaces.Remove( OperationSpecs.For( slot )
            .Surface );

        return Outcome.With( new ReleaseOperationResult( completion ) );
    }

    /// <summary>Capture, export, colour copy and the companion windows end with a message; a screenshot's message may close the overlay.</summary>
    private Outcome CompleteMessage( OperationSlot slot, OperationCompletion<OperationMessage> completion, OperationId operation )
    {
        var message = completion.TryGetValue( out var delivered ) ? delivered : new OperationMessage( completion.Describe( UiText ) );
        if ( slot == OperationSlot.ColorCopy && _clipboardNotice is { } notice && notice.Id == operation )
        {
            _clipboardNotice = null;
            if ( completion.TryGetValue( out _ ) )
            {
                message = message with { Text = notice.OnSuccess( UiText ), Feedback = null };
            }
        }

        State.Surfaces.Remove( OperationSpecs.For( slot )
            .Surface );

        FlashCopiedCapture( message, TakeCopyFlash( slot, operation ) );
        if ( !Results.IsRepeatedHelper( message.Feedback ?? completion.Failure?.Feedback ?? completion.Notice?.Feedback ) )
        {
            CloseToast( SurfaceNames.SavedToast );
        }

        if ( message is { SavedPath: { } path, Exit: false } )
        {
            // A saved file gets a toast with its actions instead of a plain notice.
            Results.Saved( path, message );
        }
        else
        {
            State.Notices.Tell( message.Describe( UiText ) );
        }

        return message.Exit
            ? Outcome.With( new ReleaseOperationResult( completion ), new Exit( "Capture completed" ) )
            : Outcome.With( new ReleaseOperationResult( completion ) );
    }

    private Outcome CompleteReview( OperationCompletion<ReviewImage> completion )
    {
        if ( !completion.TryGetValue( out var image ) )
        {
            return Fallback( OperationSlot.Review, completion );
        }

        State.Surfaces.Remove( OperationSpecs.For( OperationSlot.Review )
            .Surface );

        State.Surfaces.Push( new ReviewSurface( new ReviewContext( this ), image ) );

        return Outcome.Consumed;
    }

    private Outcome CompleteReviewDelivery( OperationCompletion<OperationMessage> completion, OperationId operation )
    {
        State
            .Surfaces.Items.OfType<ReviewSurface>( )
            .FirstOrDefault( )
            ?.Delivered( operation, completion );

        return completion.TryGetValue( out var message ) && message.Exit
            ? Outcome.With( new ReleaseOperationResult( completion ), new Exit( "Capture completed" ) )
            : Outcome.With( new ReleaseOperationResult( completion ) );
    }

    private Outcome CompleteReviewCuts( OperationCompletion<ReviewImage> completion, OperationId operation )
    {
        State
            .Surfaces.Items.OfType<ReviewSurface>( )
            .FirstOrDefault( )
            ?.CutsPrepared( operation, completion );

        return Outcome.With( new ReleaseOperationResult( completion ) );
    }

    private Outcome CompleteObjectDecode( OperationCompletion<ObjectPixelsReady> completion ) => completion.TryGetValue( out var ready )
        ? Outcome.With( new InstallObjectPixels( ready.Asset, ready.Pixels, ready.Deferred ) )
        : Fallback( OperationSlot.ObjectDecode, completion );

    private Outcome CompleteBackgroundDecode( OperationCompletion<BackgroundDecodeResult> completion )
    {
        if ( completion.TryGetValue( out var result ) )
        {
            return result is BackgroundDecoded decoded ? Outcome.With( new InstallBackgroundPixels( decoded.Asset, decoded.Pixels ) ) : Outcome.Consumed;
        }

        State.Notices.Tell( completion.Failure?.Describe( UiText ) ?? UiText.RuntimeNotices.BackgroundDecodeFailed );

        return Outcome.With( new ReleaseOperationResult( completion ) );
    }

    /// <summary>A sample goes to the open picker; one started on its own applies like a toolbar swatch and joins the recent colours.</summary>
    private Outcome CompleteColorSample( OperationCompletion<Rgba> completion )
    {
        var alone = State
                        .Surfaces.Items.OfType<EyedropperSurface>( )
                        .FirstOrDefault( )
                        ?.Alone ==
                    true;

        State.Surfaces.Remove( new( SurfaceNames.Eyedropper ) );
        var picker = State
            .Surfaces.Items.OfType<ColorPickerSurface>( )
            .FirstOrDefault( );

        if ( picker is not null && completion.TryGetValue( out var color ) )
        {
            State.Notices.Tell( UiText.RuntimeNotices.Picked( color.ToHex( ) ) );

            return picker
                .SetColor( color )
                .Combine( Outcome.With( new SetCursor( "default" ) ) );
        }

        if ( alone && completion.TryGetValue( out var picked ) )
        {
            State.Notices.Tell( UiText.RuntimeNotices.Picked( picked.ToHex( ) ) );
            Picker.RememberColor( picked );

            return ToolbarCommands
                .PreviewColor( picked )
                .Combine( Outcome.With( new SetCursor( "default" ) ) );
        }

        State.Notices.EndRequest( UiText.Capture.PortalColorPurpose, completion.Notice is null ? UiText.RuntimeNotices.ScreenColorPickingIsUnavailable : null );

        return Outcome.With( new ReleaseOperationResult( completion ), new SetCursor( "default" ) );
    }
}
