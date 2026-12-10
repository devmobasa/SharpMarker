using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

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
            if ( _cutStart is not null )
            {
                return FinishCut( button.Position );
            }

            Motion( button.Position );
            _start = null;

            return Outcome.Consumed;
        }

        for ( var i = 0; i < ButtonNames.Length; i++ )
        {
            if ( ButtonBounds( i )
                .Contains( button.Position ) )
            {
                if ( image.Region is not null )
                {
                    return RegionButton( i );
                }

                if ( i == 0 )
                {
                    _crop = _whole;

                    return Outcome.Consumed;
                }

                if ( i == 3 )
                {
                    app.Close( );

                    return Outcome.Consumed;
                }

                return Deliver( i == 1 );
            }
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
        _cutStart = null;
        if ( _start is not null )
        {
            _crop = _before;
            _start = null;
        }

        return Outcome.Consumed;
    }

    private Rect2 ButtonBounds( int index )
    {
        if ( image.Region is not null )
        {
            var column = index < RegionControls.SecondRow ? index : index - RegionControls.SecondRow;
            var columns = index < RegionControls.SecondRow ? RegionControls.SecondRow : ButtonNames.Length - RegionControls.SecondRow;
            var cell = MathF.Min( index < RegionControls.SecondRow ? 96 : 180, app.Size.Width / columns - 8 );
            var x = (app.Size.Width - cell * columns - (columns - 1) * 8) / 2 + column * (cell + 8);
            var y = MathF.Min( app.Size.Height - 94, Fit.Bottom + 6 ) + (index < RegionControls.SecondRow ? 0 : 34);

            return new( x, y, x + cell, y + 28 );
        }

        var width = MathF.Min( 96, app.Size.Width / 4 - 8 );
        var left = (app.Size.Width - width * 4 - 24) / 2 + index * (width + 8);
        var top = MathF.Min( app.Size.Height - 28, Fit.Bottom + 6 );

        return new( left, top, left + width, top + 28 );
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

        // Raised buttons with gaps between them; the default action is accented.
        var names = ButtonNames;
        for ( var i = 0; i < names.Length; i++ )
        {
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.Review +
                                                      ButtonIds[i], 0 ), ButtonBounds( i ), NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.Button, names[i],
                    Enabled: _delivery is null && (image.Region is null || RegionButtonEnabled( i )) )
                {
                    Look = Widgets.WidgetLook.Pill,
                    Checked = image.Region is null ? i == 1 : RegionButtonChecked( i )
                } ) );
        }

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.ReviewStatus, 0 ),
            new( 0, MathF.Max( 0, layout.Viewport.Height - 26 ), layout.Viewport.Width, layout.Viewport.Height ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Hint, _message ?? _instruction( app.UiText.Capture ) ) ) );
    }

    public long? NextDeadline( long now ) => null;
}

file static class LocalNames
{


    internal const string OperationTimedOut = "Operation timed out";

    internal const string Review = "review:";

    internal const string ReviewImage = "review:image";

    internal const string ReviewLabel = "review:label";

    internal const string ReviewStatus = "review:status";
}
