using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Text;

namespace SharpMarker.Interaction.Capture;

/// <summary>
/// The region picker for Copy text from screen, region screenshots and Capture region as image object. It borrows any frozen desktop
/// showing, else captures a freeze of its own that lasts until the region is chosen. The App crops the chosen region from those frozen
/// pixels, so what was shown is what is read or saved, and nothing is captured again. The measure ruler shares its window listing.
/// </summary>
internal sealed class RegionPicking( InteractionRuntime owner )
{
    internal const string CaptureRegionObjectCommand = "capture_region_object";

    internal const string MeasureCommand = "toggle_measure";

    private RegionPickerContext? _context;

    /// <summary>The picker's session: what it is for, and whether it holds the freeze it caused. <see cref="Change"/> is its only writer.</summary>
    private PickerSession _session = PickerSession.Closed;

    /// <summary>What the end of a picker that left the stack tells the App, until the change that removed it returns it.</summary>
    private Outcome? _ended;

    private Action<OperationId?, Func<UiText, string>?>? _screenshotFinished;

    /// <summary>Counts the pickers and rulers opened, so a window listing asked for by an earlier one is ignored.</summary>
    private int _generation;

    private AppState State => owner.State;

    private UiText UiText => owner.UiText;

    internal RegionPickerContext Context => _context ??= new( owner );

    internal bool Picking => State.Surfaces.Contains( RegionPickerSurface.SurfaceId );

    /// <summary>What the open picker is for; null when none is open.</summary>
    internal RegionPurpose? Purpose => _session.Purpose;

    /// <summary>The windows a click can pick, in scene coordinates, topmost first; empty until the compositor has told them.</summary>
    internal ImmutableArray<PickerWindow> Windows { get; private set; } = [];

    /// <summary>
    /// Whether this overlay can capture its output directly, as the App reports when the overlay shows. Screenshots and image objects pick
    /// their region over a frozen frame only then; otherwise a screenshot leaves the choice to the portal.
    /// </summary>
    internal bool DirectCapture { get; set; }

    /// <summary>Whether an image-object capture can pick raw pixels here, over the live desktop's frozen source.</summary>
    internal bool PicksRegions => DirectCapture && State.Backdrop.IsLive;

    private void Change( PickerEvent change ) => _session = _session.After( change );

    internal Outcome BeginScreenshot( string command, CaptureCommand capture )
    {
        var review = capture.Sink == LocalNames.Review || DirectCapture && State.Config.Capture.RegionReview;
        var native = DirectCapture && (State.Backdrop.IsLive || State.Config.Capture.IncludeDrawings || review);
        if ( review && !native )
        {
            return Refuse( static text => text.RuntimeNotices.RegionReviewNeedsDirectCaptureOfThisOutput );
        }

        return native
            ? Begin( new ScreenshotPurpose( command, capture.Sink, review, State.Config.Capture.IncludeDrawings ) )
            : owner.Chrome.StartOperation( capture );
    }

    internal Outcome Begin( RegionPurpose purpose )
    {
        if ( purpose is ImageObjectPurpose && !owner.Publisher.AdmitNewShapes( 1 ) )
        {
            return Outcome.Consumed;
        }

        var slot = purpose switch
        {
            TextPurpose => OperationSlot.TextRecognition,
            ScreenshotPurpose or QuestionPurpose => OperationSlot.Capture,
            _ => OperationSlot.ShapeClipboard
        };

        if ( State.Operations.IsBusy( slot ) )
        {
            return Refuse( text => text.Operations.BusyLabels[slot] ?? text.Operations.Finish );
        }

        // A screenshot or an image object is saved exactly; only pixels read directly from this output are exact.
        if ( purpose is not TextPurpose && State.Viewport.Frozen is { Verified: false } )
        {
            return Refuse( static text => text.RuntimeNotices.RegionCaptureNeedsExactCapture );
        }

        var outcome = owner.EndInProgress( InProgress.StylePreview | InProgress.Text | InProgress.Capture, "Pick a region" );

        Change( new PickerEvent.Opened( purpose ) );
        Windows = [];
        _generation++;
        owner.SettleView( );
        var target = (purpose as QuestionPurpose)?.Question.Target ?? QuestionTarget.Screen;
        State.Surfaces.Push( new RegionPickerSurface( Context, owner.Held.Pointer, target ) );
        outcome = outcome.Combine( new( true, [
            new SetCursor( "crosshair" ),
            .. State.Backdrop.IsLive && target != QuestionTarget.Region ? new Effect[] { new ListWindows( _generation ) } : []
        ] ) );

        // A zoom freeze already on its way serves the picker as well.
        return State.Viewport.Frozen is not null || State.Freeze.Capturing
            ? outcome
            : outcome.Combine( owner.Scenes.RequestZoomCapture( verified: purpose is not TextPurpose ) );
    }

    private Outcome Refuse( Func<UiText, string> reason )
    {
        State.Notices.Tell( reason( UiText ) );

        return Outcome.Refused( new CommandRefusalNotice( reason ) );
    }

    internal bool TryTrackScreenshot( string command, Action<OperationId?, Func<UiText, string>?> finished )
    {
        if ( Purpose is not ScreenshotPurpose screenshot || screenshot.Command != command || _screenshotFinished is not null )
        {
            return false;
        }

        _screenshotFinished = finished;

        return true;
    }

    /// <summary>Whether the measure ruler is open.</summary>
    internal bool Measuring => State.Surfaces.Contains( MeasureSurface.SurfaceId );

    /// <summary>
    /// Opens the measure ruler, or closes it when open. It captures nothing, so it works on any scene; on the transparent one it asks for the
    /// compositor's windows, which a click measures, as the region picker does.
    /// </summary>
    internal Outcome ToggleMeasure( )
    {
        if ( Measuring )
        {
            return EndMeasure( );
        }

        var outcome = owner.EndInProgress( InProgress.StylePreview | InProgress.Text | InProgress.Capture, "Measure" );

        Windows = [];
        _generation++;
        State.Surfaces.Push( new MeasureSurface( Context ) );
        ImmutableArray<Effect> effects =
            State.Backdrop.IsLive ? [new SetCursor( "crosshair" ), new ListWindows( _generation )] : [new SetCursor( "crosshair" )];

        return outcome.Combine( new( true, effects ) );
    }

    internal Outcome EndMeasure( )
    {
        State.Surfaces.Remove( MeasureSurface.SurfaceId );
        Windows = [];

        return Outcome.With( new SetCursor( "default" ) );
    }

    /// <summary>The compositor's windows on this output for the picker or the ruler that asked, on its own desktop at 100%, topmost first.</summary>
    internal Outcome ShowWindows( int picker, IReadOnlyList<PickerWindow> windows )
    {
        if ( !Picking && !Measuring || picker != _generation )
        {
            return Outcome.Ignored;
        }

        Windows = [.. windows];
        if ( windows.Count == 0 && Purpose is QuestionPurpose { Question.Target: QuestionTarget.Window } question )
        {
            question.Question.CaptureFailed( );

            return End( "" );
        }

        return Outcome.Consumed;
    }

    /// <summary>Acts on the region the user chose, given on screen, in the frozen desktop's own coordinates.</summary>
    internal Outcome Choose( Rect2 screen )
    {
        if ( State.Viewport.Frozen is not { } frozen || Purpose is not { } purpose )
        {
            return Outcome.Consumed;
        }

        var viewport = State.Viewport;
        var region = Coordinates( screen );
        if ( purpose is TextPurpose )
        {
            return ReadScreenText( frozen, region, screen );
        }

        // A zoom's freeze still on its way when the picker opened may have come from the portal.
        if ( !frozen.Verified )
        {
            return EndWithNotice( static text => text.RuntimeNotices.RegionCaptureNeedsExactCapture );
        }

        if ( purpose is QuestionPurpose question )
        {
            question.Question.Pick( region );

            return End( "" );
        }

        if ( purpose is ScreenshotPurpose { Review: true } review )
        {
            var preparing = State.Operations.Admit( OperationSlot.Review, UiText.Operations );
            if ( !preparing.Accepted )
            {
                return End( preparing.Refusal ?? UiText.Operations.Finish );
            }

            var prepare = new PrepareRegionReview( preparing.Id, State.Session, viewport, frozen.Asset, region, review.IncludeDrawings );
            var closed = End( "", preparing.Id );
            State.Surfaces.Push( new ProgressSurface( owner.Operations, OperationSlot.Review ) );

            return Outcome
                .With( prepare )
                .Combine( closed );
        }

        var slot = purpose is ScreenshotPurpose ? OperationSlot.Capture : OperationSlot.ShapeClipboard;
        var admission = State.Operations.Admit( slot, UiText.Operations );
        if ( !admission.Accepted )
        {
            return End( admission.Refusal ?? "" );
        }

        // The App takes the pixels as it reads this request, before the picker's own freeze ends.
        Effect request;
        if ( purpose is ScreenshotPurpose screenshot )
        {
            owner.Chrome.LabelCaptureDelivery( screenshot.Sink );
            owner.AwaitRegionFlash( slot, admission.Id, screen );
            request = new CaptureScreen( admission.Id, "region", screenshot.Sink ) { Region = region, Frozen = frozen.Asset };
        }
        else
        {
            request = new CaptureRegionObject( admission.Id, State.Scene.Id, viewport ) { Region = region, Frozen = frozen.Asset };
        }

        // The pixels are already in hand, so the request starts as a delivery: its chip, not a modal acquisition, while it saves or copies.
        var ended = End( "", admission.Id );
        State.Surfaces.Push( new DeliverySurface( owner.Operations, slot,
            purpose is ScreenshotPurpose ? owner.CaptureDeliveryCaption : static text => text.RuntimeNotices.AddingImage ) );

        return Outcome
            .With( request )
            .Combine( ended );
    }

    /// <summary>
    /// A region chosen on screen, where the frozen pixels it crops are: this monitor's own desktop at 100% for the live desktop, at any zoom
    /// and on any monitor of a shared canvas, and the screen itself for a screenshot of a board.
    /// </summary>
    internal Rect2 Coordinates( Rect2 screen )
    {
        if ( Purpose is ScreenshotPurpose && !State.Backdrop.IsLive )
        {
            return screen;
        }

        return State.Viewport.ToDesktop( screen );
    }

    private Outcome ReadScreenText( FrozenBackground frozen, Rect2 region, Rect2 screen )
    {
        var admission = State.Operations.Admit( OperationSlot.TextRecognition, UiText.Operations );
        if ( !admission.Accepted )
        {
            return End( admission.Refusal ?? "" );
        }

        owner.AwaitRegionFlash( OperationSlot.TextRecognition, admission.Id, screen );

        // The App takes the pixels as it reads this request, before the picker's own freeze ends.
        var read = Outcome.With( new RecognizeText( admission.Id, frozen.Asset, region, State.Viewport.Size, State.Config.Capture.OcrLanguages ) );
        var ended = End( "" );
        State.Surfaces.Remove( TextScanSurface.SurfaceId );
        State.Surfaces.Push( new TextScanSurface( Context, screen ) );

        return read.Combine( ended );
    }

    /// <summary>Closes the picker: taking it off the stack ends it, and what its end tells the App is returned here.</summary>
    internal Outcome End( string notice, OperationId? delivery = null, Func<UiText, string>? reason = null )
    {
        var finished = TakeScreenshotWait( );
        if ( !State.Surfaces.Remove( RegionPickerSurface.SurfaceId ) )
        {
            Left( );
        }

        if ( notice.Length > 0 )
        {
            State.Notices.Tell( notice );
        }

        finished?.Invoke( delivery, reason ?? (notice.Length > 0 ? _ => notice : null) );

        return WithEnd( Outcome.Consumed );
    }

    private Outcome EndWithNotice( Func<UiText, string> notice ) => End( notice( UiText ), reason: notice );

    private Action<OperationId?, Func<UiText, string>?>? TakeScreenshotWait( )
    {
        var finished = _screenshotFinished;
        _screenshotFinished = null;

        return finished;
    }

    /// <summary>
    /// The picker left the stack, however it left. At 100% a freeze it is still waiting for is canceled and the freeze it caused ends, its
    /// pixels leaving memory after any read has taken them; a user's, zoom's or blur's freeze stays. What this tells the App waits for the
    /// change that removed the picker to return it, through <see cref="WithEnd"/>.
    /// </summary>
    internal void Left( )
    {
        (Purpose as QuestionPurpose)?.Question.LeftPicker( );
        var keepsZoomFreeze = State.Backdrop.IsLive && State.Viewport.Zoom > 1;
        var own = _session.OwnFreeze is { } asset && !keepsZoomFreeze && State.Viewport.Frozen?.Asset == asset;
        Change( PickerEvent.Gone );
        Windows = [];
        ImmutableArray<OperationId> canceled = !keepsZoomFreeze && !State.Freeze.HeldByUser ? State.Freeze.CancelCapture( ) : [];
        if ( own )
        {
            State.Freeze.Clear( );
        }
        else
        {
            State.Freeze.ReleaseUnheld( );
        }

        Outcome ended = new( true, [
            new SetCursor( "default" ), .. own ? new Effect[] { new ClearFrozenAsset( ) } : [],
            .. canceled.Select( id => ( Effect ) new CancelOperation( id ) )
        ] );

        _ended = _ended is { } earlier ? earlier.Combine( ended ) : ended;
        TakeScreenshotWait( )?.Invoke( null, null );
    }

    /// <summary>
    /// Adds what the end of a picker that left the stack tells the App to <paramref name="result"/>, once. With none waiting it returns
    /// <paramref name="result"/> as it is, so every entry point can ask without allocating.
    /// </summary>
    internal Outcome WithEnd( Outcome result )
    {
        if ( _ended is not { } ended )
        {
            return result;
        }

        _ended = null;

        return result.Combine( ended );
    }

    /// <summary>
    /// A blur published on its own freeze: the picker now only borrows it, even when the pixels match the freeze it caused, so ending the
    /// picker leaves the blur's freeze showing.
    /// </summary>
    internal void YieldFreeze( ) => Change( PickerEvent.Yielded );

    /// <summary>A freeze arriving at 100% for the picker is its own unless the user explicitly holds it.</summary>
    internal void ClaimFreeze( AssetId asset )
    {
        if ( Picking && Purpose is not QuestionPurpose && (State.Viewport.Zoom <= 1 || !State.Backdrop.IsLive) && !State.Freeze.HeldByUser )
        {
            Change( new PickerEvent.FreezeClaimed( asset ) );
        }
    }

    /// <summary>A picker whose freeze never came, or failed, gives up rather than waiting on.</summary>
    internal Outcome Tick( )
    {
        var freezing = State.Freeze.Capturing || State.Operations.IsBusy( OperationSlot.RedactionFreeze );
        if ( !Picking || State.Viewport.Frozen is not null || freezing )
        {
            return Outcome.Ignored;
        }

        return EndWithNotice( Purpose is TextPurpose
            ? static text => text.RuntimeNotices.ScreenCaptureForTextRecognitionFailed
            : static text => text.RuntimeNotices.ExactCaptureFailed );
    }
}

file static class LocalNames
{
    internal const string Review = "review";
}
