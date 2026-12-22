using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Capture;

public sealed record ReviewVisual( ReadOnlyMemory<byte> Preview, Rect2 ImageBounds, Rect2 CropBounds, bool DimTrim = false )
{
    public Rect2? CutBand { get; init; }

    public bool CutRows { get; init; }

    public bool CropLocked { get; init; }
}

/// <summary>Modal review owns integer crop coordinates; workers receive one immutable delivery request.</summary>
internal sealed partial class ReviewSurface( ReviewContext app, ReviewImage image ) : ILocalizedCommandRefusal
{
    private PixelCrop _crop = new( 0, 0, image.Width, image.Height );

    private readonly PixelCrop _whole = new( 0, 0, image.Width, image.Height );

    private Point2? _start;

    private Point2 _screenStart;

    private PixelCrop _before;

    private CropHandle _handle;

    private int? _pressed;

    private OperationId? _delivery;

    private bool _includeDrawings = image.Region is { IncludeDrawings: true, Drawings: not null };

    private ReviewImage SelectedImage => _includeDrawings && image.Region?.Drawings is { } drawings ? drawings : image;

    private string? _message = image.Region?.DrawingsFailure?.Format( app.UiText );

    private Func<CaptureText, string> _instruction = InitialInstruction( image );

    private static Func<CaptureText, string> InitialInstruction( ReviewImage capture )
    {
        if ( capture.Region is null )
        {
            return static text => text.EnterCtrlCCopyCtrlSSaveRReset;
        }

        return static text => text.RegionHint;
    }

    private void Instruct( Func<CaptureText, string> instruction )
    {
        _message = null;
        _instruction = instruction;
    }

    public SurfaceId Id { get; } = new( SurfaceNames.Review );

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.HidePresentation;

    public int StackOrder => 70;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.Capture.CloseReviewFirst;

    /// <summary>Monitor moves reach their command, as their keys do, so it explains why review must close first.</summary>
    public Outcome? HandleCommand( string name ) => name is CommandNames.FocusNextOutput or CommandNames.FocusPrevOutput ? Outcome.Ignored : null;

    public bool Contains( Point2 point ) => true;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => button == MouseButton.Left ? Claim.Capture : Claim.Consume;

    private Rect2 Fit => ReviewGeometry.Fit( image.Region is null ? app.Size : new( app.Size.Width, MathF.Max( 1, app.Size.Height - 100 ) ), image.Width,
        image.Height );

    public Outcome Handle( InputEvent input ) => input switch
    {
        KeyEvent { Pressed: true } key => app.OutputShortcut( key ) ?? Key( key ),
        PointerButton { Button: MouseButton.Left } button => Button( button ),
        PointerMoved motion => Motion( motion.Position ),
        InteractionCanceled => CancelDrag( ),
        Tick => CheckTimeout( ),
        _ => Outcome.Consumed
    };

    internal void Tell( string message ) => _message = message;

    private Outcome CheckTimeout( )
    {
        if ( _preview is CutPreview.Preparing { Work: var work } && !app.CutsPending( work ) )
        {
            ChangePreview( CutPreviewEvent.TimedOut( work ) );
            _message = app.UiText.Capture.CutPreviewTimedOut;
        }

        if ( _delivery is { } operation && !app.Pending( operation ) )
        {
            _delivery = null;
            _message = app.UiText.Capture.TimedOutRetryCopyOrSave;
        }

        return Outcome.Consumed;
    }

    internal void Delivered( OperationId operation, OperationCompletion<OperationMessage> result )
    {
        if ( _delivery != operation )
        {
            return;
        }

        _delivery = null;
        if ( result.Failure is { Feedback: FixedWorkerNotice { Kind: WorkerNoticeId.OperationTimeout } } or { Text: LocalNames.OperationTimedOut } )
        {
            _message = app.UiText.Capture.TimedOutRetryCopyOrSave;
        }
        else if ( result.TryGetValue( out var done ) )
        {
            _message = done.Describe( app.UiText );
        }
        else
        {
            _message = result.Describe( app.UiText );
        }

        if ( image.Region is { } region && result.TryGetValue( out var message ) )
        {
            app.Finished( message, CropFlash( region ) );
        }
    }

    private Outcome Key( KeyEvent key )
    {
        if ( key.Key == KeyCode.Escape )
        {
            return Escape( );
        }

        if ( _delivery is not null )
        {
            return Outcome.Consumed;
        }

        if ( image.Region is not null && RegionKey( key ) is { } regionOutcome )
        {
            return regionOutcome;
        }

        if ( key.Key == KeyCode.Enter || key.Key == KeyCode.C && key.Mods.HasFlag( Modifiers.Ctrl ) )
        {
            return Deliver( true );
        }

        if ( key.Key == KeyCode.S && key.Mods.HasFlag( Modifiers.Ctrl ) )
        {
            return Deliver( false );
        }

        if ( key is { Key: KeyCode.R, Mods: Modifiers.None } )
        {
            _crop = _whole;
        }

        Nudge( key );

        return Outcome.Consumed;
    }

    private Outcome Escape( )
    {
        if ( _delivery is { } operation )
        {
            Instruct( static text => text.CancellationRequestedAwaitingDeliveryOutcome );

            return app.Cancel( operation );
        }

        if ( _start is not null || _cutStart is not null )
        {
            return CancelDrag( );
        }

        if ( _cutArmed )
        {
            return ToggleCut( );
        }

        app.Close( );

        return app.CancelCuts( );
    }

    private void Nudge( KeyEvent key )
    {
        if ( _cutArmed || !_cuts.IsEmpty )
        {
            return;
        }

        var before = _crop;
        var delta = key.Mods.HasFlag( Modifiers.Shift ) ? 10 : 1;
        var dx = key.Key == KeyCode.ArrowLeft ? -delta : key.Key == KeyCode.ArrowRight ? delta : 0;
        var dy = key.Key == KeyCode.ArrowUp ? -delta : key.Key == KeyCode.ArrowDown ? delta : 0;
        if ( dx != 0 || dy != 0 )
        {
            var edge = key.Mods.HasFlag( Modifiers.Alt ) ? CropHandle.Left | CropHandle.Top : CropHandle.Right | CropHandle.Bottom;
            var handle = key.Mods.HasFlag( Modifiers.Ctrl ) ? edge : CropHandle.Move;
            _crop = ReviewGeometry.Drag( _crop, _whole, handle, default, new( dx, dy ) );
        }

        if ( _crop != before )
        {
            _redoCuts = [];
        }
    }

    private Outcome Deliver( bool clipboard, string? sink = null )
    {
        if ( !CutPreviewReady )
        {
            return Outcome.Consumed;
        }

        var screenshotDrawings = image.Region is null ? ( bool? ) null : _includeDrawings;
        var admitted = app.Deliver( OutputImage, OutputCrop, clipboard, sink, screenshotDrawings );
        _delivery = admitted.Id;
        if ( _delivery is not null )
        {
            _start = null;
            _cutStart = null;
            Instruct( static text => text.DeliveringEscapeRequestsCancellation );
        }

        return admitted.Outcome;
    }

    private Outcome Button( PointerButton button )
    {
        if ( _delivery is not null )
        {
            return Outcome.Consumed;
        }

        if ( !button.Pressed )
        {
            if ( _pressed is not null )
            {
                return ReleaseButton( button.Position );
            }

            if ( _cutStart is not null )
            {
                return FinishCut( button.Position );
            }

            Motion( button.Position );
            _start = null;

            return Outcome.Consumed;
        }

        _pressed = ButtonAt( button.Position );
        if ( _pressed is not null )
        {
            return Outcome.Consumed;
        }

        if ( image.Region is not null && (_cutArmed || !_cuts.IsEmpty) )
        {
            BeginCut( button.Position );

            return Outcome.Consumed;
        }

        _before = _crop;
        _screenStart = button.Position;
        _start = ReviewGeometry.ImagePoint( Fit, image.Width, button.Position );
        _handle = ReviewGeometry.Hit( ReviewGeometry.ScreenCrop( Fit, image.Width, _crop ), button.Position );

        return Outcome.Consumed;
    }

    /// <summary>A press that slid off its button before the release does nothing.</summary>
    private Outcome ReleaseButton( Point2 point )
    {
        var pressed = _pressed;
        _pressed = null;
        if ( pressed is not { } index || ButtonAt( point ) != index )
        {
            return Outcome.Consumed;
        }

        return image.Region is null ? ExportButton( index ) : RegionButton( index );
    }

    private Outcome ExportButton( int index )
    {
        switch ( index )
        {
            case ExportControls.Reset:
                _crop = _whole;

                return Outcome.Consumed;
            case ExportControls.Close:
                app.Close( );

                return Outcome.Consumed;
            default:
                return Deliver( index == ExportControls.Copy );
        }
    }

    /// <summary>The pointer of the grip that a drag holds, or of what a press here would do.</summary>
    public string Cursor( Point2 point )
    {
        if ( _start is not null )
        {
            return HandleCursor( _handle );
        }

        if ( _delivery is not null || _pressed is not null || ButtonAt( point ) is not null )
        {
            return LocalNames.DefaultCursor;
        }

        if ( _cutArmed || !_cuts.IsEmpty )
        {
            return _cutStart is not null || CanCutAt( point ) ? LocalNames.Crosshair : LocalNames.DefaultCursor;
        }

        return HandleCursor( ReviewGeometry.Hit( ReviewGeometry.ScreenCrop( Fit, image.Width, _crop ), point ) );
    }

    private static string HandleCursor( CropHandle handle ) => handle switch
    {
        CropHandle.Left or CropHandle.Right => ProtocolNames.EwResize,
        CropHandle.Top or CropHandle.Bottom => ProtocolNames.NsResize,
        CropHandle.Left | CropHandle.Top or CropHandle.Right | CropHandle.Bottom => ProtocolNames.NwseResize,
        CropHandle.Right | CropHandle.Top or CropHandle.Left | CropHandle.Bottom => ProtocolNames.NeswResize,
        CropHandle.Move => LocalNames.Move,
        _ => LocalNames.Crosshair
    };

    private Outcome Motion( Point2 point )
    {
        if ( _cutStart is not null )
        {
            UpdateCut( point );

            return Outcome.Consumed;
        }

        if ( _start is { } start &&
             (_handle != CropHandle.NewRectangle || MathF.Abs( point.X - _screenStart.X ) >= 3 || MathF.Abs( point.Y - _screenStart.Y ) >= 3) )
        {
            _crop = ReviewGeometry.Drag( _before, _whole, _handle, start, ReviewGeometry.ImagePoint( Fit, image.Width, point ) );
            if ( _crop != _before )
            {
                _redoCuts = [];
            }
        }

        return Outcome.Consumed;
    }

    private Outcome CancelDrag( )
    {
        _pressed = null;
        _cutStart = null;
        if ( _start is not null )
        {
            _crop = _before;
            _start = null;
        }

        return Outcome.Consumed;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var fit = Fit;
        var crop = ReviewGeometry.ScreenCrop( fit, image.Width, _crop );
        if ( CutImage is not null )
        {
            fit = CollapsedBounds;
            crop = fit;
        }

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.ReviewImage, 0 ), new( 0, 0, layout.Viewport.Width, layout.Viewport.Height ), NodeSpace.Screen,
            new ReviewVisual( OutputImage.Preview, fit, crop, image.Region is not null )
            {
                CutBand = CutBandBounds,
                CutRows = _cutAxis == ReviewCutAxis.Rows,
                CropLocked = _cutArmed || !_cuts.IsEmpty
            } ) );

        var label = app.UiText.Capture.PxOf( OutputCrop.Width, OutputCrop.Height, image.Width, image.Height, image.Caption.Format( app.UiText ) );
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.ReviewLabel, 0 ), new( 0, 0, layout.Viewport.Width, 26 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Label, label ) ) );

        BuildButtons( builder );

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.ReviewStatus, 0 ),
            new( 0, MathF.Max( 0, layout.Viewport.Height - 26 ), layout.Viewport.Width, layout.Viewport.Height ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Hint, _message ?? _instruction( app.UiText.Capture ) ) ) );
    }

    /// <summary>
    /// Raised buttons with gaps between them, of which only the default action is accented. What a button turns on or off is a checkbox on
    /// the same kind of plate, so that it does not look like a second default.
    /// </summary>
    private void BuildButtons( DisplayListBuilder builder )
    {
        var names = ButtonNames;
        for ( var index = 0; index < names.Length; index++ )
        {
            var owner = LocalNames.Review + ButtonIds[index];
            var bounds = ButtonBounds( index );
            var toggle = image.Region is null ? null : RegionToggle( index );
            var button = new WidgetVisual( WidgetKinds.Button, names[index], ButtonEnabled( index ), Pressed: _pressed == index )
            {
                Look = toggle is null ? WidgetLook.Pill : WidgetLook.Check,
                Checked = toggle ?? IsDefault( index )
            };

            if ( toggle is not null )
            {
                var plate = new WidgetVisual( WidgetKinds.Button, "", button.Enabled, Pressed: button.Pressed ) { Look = WidgetLook.Pill };
                builder.Add( new( new( NodeLayer.Overlay, owner + LocalNames.Plate, 0 ), bounds, NodeSpace.Screen, plate ) );
            }

            builder.Add( new( new( NodeLayer.Overlay, owner, 0 ), bounds, NodeSpace.Screen, button ) );
        }
    }

    private bool ButtonEnabled( int index ) => _delivery is null && (image.Region is null || RegionButtonEnabled( index ));

    public long? NextDeadline( long now ) => null;
}

file static class LocalNames
{
    internal const string Review = "review:";

    internal const string Plate = ":plate";

    internal const string DefaultCursor = "default";

    internal const string Crosshair = "crosshair";

    internal const string Move = "move";

    internal const string OperationTimedOut = "Operation timed out";

    internal const string ReviewImage = "review:image";

    internal const string ReviewLabel = "review:label";

    internal const string ReviewStatus = "review:status";
}
