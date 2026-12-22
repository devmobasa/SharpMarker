using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Capture;

internal sealed partial class ReviewSurface
{
    private ImmutableArray<ReviewCut> _cuts = [];

    private ImmutableArray<ReviewCut> _redoCuts = [];

    private bool _cutArmed;

    private Point2? _cutStart;

    private Point2 _cutCurrent;

    private ReviewCutAxis? _cutAxis;

    /// <summary>The preview of the cuts, moved only by <see cref="CutPreview.After"/>; only <see cref="ChangePreview"/> assigns it.</summary>
    private CutPreview _preview = CutPreview.None;

    /// <summary>The only writer of the cut preview.</summary>
    private void ChangePreview( CutPreviewEvent change ) => _preview = _preview.After( change );

    private ReviewImage? CutImage => (_preview as CutPreview.Ready)?.Image;

    private bool CutPreviewReady => _preview.Usable;

    private ReviewImage OutputImage => CutImage ?? SelectedImage;

    private PixelCrop OutputCrop => CutImage is { } output ? new( 0, 0, output.Width, output.Height ) : _crop;

    private Rect2 CollapsedBounds
    {
        get
        {
            var source = ReviewGeometry.ScreenCrop( Fit, image.Width, _crop );
            var scale = Fit.Width / image.Width;

            return new( source.Left, source.Top, source.Left + OutputCrop.Width * scale, source.Top + OutputCrop.Height * scale );
        }
    }

    private Rect2? CutBoardBounds
    {
        get
        {
            if ( CutImage is not { } output || image.Region is not { } region )
            {
                return null;
            }

            var sx = region.Bounds.Width / image.Width;
            var sy = region.Bounds.Height / image.Height;
            var left = region.Bounds.Left + _crop.Left * sx;
            var top = region.Bounds.Top + _crop.Top * sy;

            return new( left, top, left + output.Width * sx, top + output.Height * sy );
        }
    }

    private Outcome? CutKey( KeyEvent key ) => key switch
    {
        { Key: KeyCode.X, Mods: Modifiers.None } => ToggleCut( ),
        { Key: KeyCode.Z, Mods: Modifiers.Ctrl } => UndoCut( ),
        { Key: KeyCode.Y, Mods: Modifiers.Ctrl } => RedoCut( ),
        { Key: KeyCode.Z, Mods: Modifiers.Ctrl | Modifiers.Shift } => RedoCut( ),
        { Key: KeyCode.R, Mods: Modifiers.None } => ResetCuts( ),
        _ => null
    };

    private Outcome ToggleCut( )
    {
        CancelDrag( );
        _cutArmed = !_cutArmed;
        UpdateCutHint( );

        return Outcome.Consumed;
    }

    private void UpdateCutHint( )
    {
        if ( _preview is CutPreview.Preparing )
        {
            Instruct( static text => text.UpdatingCutPreview );

            return;
        }

        if ( _preview is CutPreview.Failure )
        {
            return;
        }

        if ( _cutArmed )
        {
            Instruct( static text => text.CutModeHint );
        }
        else
        {
            Instruct( static text => text.XCutCtrlZUndoCtrlYRedoR );
        }
    }

    private bool CanCutAt( Point2 point ) => _cutArmed && CutPreviewReady && CollapsedBounds.Contains( point );

    private void BeginCut( Point2 point )
    {
        if ( !CanCutAt( point ) )
        {
            return;
        }

        _cutStart = point;
        _cutCurrent = point;
        _cutAxis = null;
    }

    private void UpdateCut( Point2 point )
    {
        _cutCurrent = point;
        if ( _cutStart is not { } start || _cutAxis is not null )
        {
            return;
        }

        var dx = point.X - start.X;
        var dy = point.Y - start.Y;
        if ( dx * dx + dy * dy >= CutNames.DragThresholdPixels * CutNames.DragThresholdPixels )
        {
            _cutAxis = MathF.Abs( dy ) > MathF.Abs( dx ) ? ReviewCutAxis.Rows : ReviewCutAxis.Columns;
        }
    }

    private ReviewCut? CurrentCut
    {
        get
        {
            if ( _cutStart is not { } start || _cutAxis is not { } axis )
            {
                return null;
            }

            var bounds = CollapsedBounds;
            var scale = Fit.Width / image.Width;
            if ( scale <= 0 )
            {
                return null;
            }

            var rows = axis == ReviewCutAxis.Rows;
            var first = rows ? (start.Y - bounds.Top) / scale : (start.X - bounds.Left) / scale;
            var second = rows ? (_cutCurrent.Y - bounds.Top) / scale : (_cutCurrent.X - bounds.Left) / scale;
            var extent = rows ? OutputCrop.Height : OutputCrop.Width;
            var low = Math.Clamp( ( int ) MathF.Floor( MathF.Min( first, second ) ), 0, extent );
            var high = Math.Clamp( ( int ) MathF.Ceiling( MathF.Max( first, second ) ), 0, extent );

            return high > low ? new( axis, low, high ) : null;
        }
    }

    private Rect2? CutBandBounds
    {
        get
        {
            if ( CurrentCut is not { } cut )
            {
                return null;
            }

            var bounds = CollapsedBounds;
            var scale = Fit.Width / image.Width;
            if ( cut.Axis == ReviewCutAxis.Rows )
            {
                return new( bounds.Left, bounds.Top + cut.Start * scale, bounds.Right, bounds.Top + cut.End * scale );
            }

            return new( bounds.Left + cut.Start * scale, bounds.Top, bounds.Left + cut.End * scale, bounds.Bottom );
        }
    }

    private Outcome FinishCut( Point2 point )
    {
        UpdateCut( point );
        var cut = CurrentCut;
        _cutStart = null;
        if ( cut is not { } band )
        {
            return Outcome.Consumed;
        }

        var extent = band.Axis == ReviewCutAxis.Rows ? OutputCrop.Height : OutputCrop.Width;
        if ( band.End - band.Start >= extent )
        {
            _message = app.UiText.Capture.ThatCutWouldRemoveTheEntireRemainingImage;

            return Outcome.Consumed;
        }

        _cuts = _cuts.Add( band );
        _redoCuts = [];

        return RefreshCuts( );
    }

    private Outcome UndoCut( )
    {
        if ( _cuts.IsEmpty )
        {
            return Outcome.Consumed;
        }

        _redoCuts = _redoCuts.Add( _cuts[^1] );
        _cuts = _cuts.RemoveAt( _cuts.Length - 1 );

        return RefreshCuts( );
    }

    private Outcome RedoCut( )
    {
        if ( _redoCuts.IsEmpty )
        {
            return Outcome.Consumed;
        }

        _cuts = _cuts.Add( _redoCuts[^1] );
        _redoCuts = _redoCuts.RemoveAt( _redoCuts.Length - 1 );

        return RefreshCuts( );
    }

    private Outcome ResetCuts( )
    {
        if ( _cuts.IsEmpty && _redoCuts.IsEmpty )
        {
            _crop = _whole;
        }

        _cuts = [];
        _redoCuts = [];

        return RefreshCuts( );
    }

    private Outcome RefreshCuts( )
    {
        _cutStart = null;
        _start = null;
        ChangePreview( CutPreviewEvent.Cleared );
        if ( _cuts.IsEmpty )
        {
            UpdateCutHint( );

            return app.CancelCuts( );
        }

        var work = app.PrepareCuts( SelectedImage, _crop, _cuts );
        ChangePreview( CutPreviewEvent.Started( work.Id ) );
        Instruct( static text => text.UpdatingCutPreview );

        return work.Outcome;
    }

    internal void CutsPrepared( OperationId operation, OperationCompletion<ReviewImage> result )
    {
        if ( !_preview.Awaits( operation ) )
        {
            return;
        }

        var prepared = result.TryGetValue( out var output );
        ChangePreview( CutPreviewEvent.Prepared( operation, prepared ? output : null ) );
        if ( prepared )
        {
            UpdateCutHint( );
        }
        else
        {
            _message = app.UiText.Capture.CutPreviewFailed( result.Describe( app.UiText ) );
        }
    }

    private static class CutNames
    {
        internal const int DragThresholdPixels = 4;
    }
}
