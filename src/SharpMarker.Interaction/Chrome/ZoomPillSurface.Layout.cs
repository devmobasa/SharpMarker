using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ZoomPillSurface
{
    private bool IsWanted
    {
        get
        {
            if ( !Pill )
            {
                return Chip is not null;
            }

            var options = app.StatusBarOptions;
            if ( options.ZoomPillOnlyWhenZoomed )
            {
                return app.Zoom > 1 || app.IsChecked( CommandNames.ToggleFreeze );
            }

            if ( options.ZoomPillPosition == BadgePosition.BottomRight && options.ZoomPillFontSize == ZoomPillNames.DefaultFontSize &&
                 options.ZoomPillPadding == ZoomPillNames.DefaultPadding && options.ZoomPillFontFamily is null )
            {
                return Wanted( app.Size, app.Zoom, app.StatusBarAvailable, app.FrozenChipVisible, true );
            }

            return app.Zoom > 1 || app.FrozenChipVisible || app.StatusBarAvailable;
        }
    }

    private const int PartEdgeCount = 5;

    private const float Margin = 8;

    private const float MinimumHeight = 24;

    private const float DefaultContentHeight = 20;

    private const float MinimumButtonWidth = 32;

    private const float DefaultValueWidth = 84;

    private const float DefaultResetWidth = 76;

    private const float LabelInset = 8;

    private const float FrozenWidth = 156;

    /// <summary>What the pill was measured for: the output, the chrome revision for its options and language, and the fonts.</summary>
    private (Size2 Size, long Chrome, FontCatalog? Fonts, bool Pan)? _geometryBasis;

    private (Rect2 Home, Rect2? Toolbar)? _placementBasis;

    private Rect2 _home;

    private Rect2 _bounds;

    private readonly float[] _edges = new float[PartEdgeCount];

    private readonly float[] _panEdges = new float[PanButtonCount + 1];

    private readonly List<Rect2> _toolbarObstacles = [];

    private HelpStyleVisual Style => new( app.StatusBarOptions.ZoomPillFontSize / ZoomPillNames.DefaultFontSize, 1,
        Color( app.StatusBarOptions.ZoomPillBackground ), null, Color( app.StatusBarOptions.ZoomPillText ) )
    { FontFamily = app.StatusBarOptions.ZoomPillFontFamily };

    private HelpStyleVisual StyleFor( bool enabled )
    {
        var style = Style;

        return enabled ? style : style with { TextColor = null };
    }

    private static Rgba? Color( string? value ) => Rgba.TryParseHex( value, out var color ) ? color : null;

    private Rect2 Bounds
    {
        get
        {
            UpdateGeometry( );

            return PlaceAroundToolbar( );
        }
    }

    private void UpdateGeometry( )
    {
        var basis = (app.Size, app.Revisions.Chrome, app.Fonts, PanShown);
        if ( _geometryBasis == basis )
        {
            return;
        }

        _geometryBasis = basis;
        var options = app.StatusBarOptions;
        var scale = options.ZoomPillFontSize / ZoomPillNames.DefaultFontSize;
        var extra = 2 * (options.ZoomPillPadding - ZoomPillNames.DefaultPadding);
        var button = MathF.Max( MinimumButtonWidth, MinimumButtonWidth * scale + extra );
        var value = LabelWidth( DefaultValueWidth * scale + extra, app.UiText.Zoom.Percentage( Viewport.MaxZoom, true ) );
        var reset = LabelWidth( DefaultResetWidth * scale + extra, app.UiText.Zoom.Reset );
        _edges[1] = button;
        _edges[2] = button + value;
        _panEdges[0] = 2 * button + value;
        for ( var index = 1; index < _panEdges.Length; index++ )
        {
            _panEdges[index] = _panEdges[index - 1] + button;
        }

        _edges[3] = PanShown ? _panEdges[^1] : _panEdges[0];
        _edges[4] = _edges[3] + reset;
        var height = MathF.Max( MinimumHeight, DefaultContentHeight * scale + 2 * options.ZoomPillPadding );
        _home = CornerBounds( app.Size, options.ZoomPillPosition, _edges[^1], height );
    }

    private Rect2 PlaceAroundToolbar( )
    {
        var basis = (_home, app.ToolbarBounds);
        if ( _placementBasis == basis )
        {
            return _bounds;
        }

        _placementBasis = basis;
        _bounds = _home;
        if ( basis.Item2 is { } toolbar )
        {
            _toolbarObstacles.Clear( );
            _toolbarObstacles.Add( toolbar.Inflate( Margin ) );
            var shift = PanelPlacement.Clear( _bounds, default, _toolbarObstacles, app.Size, false );
            if ( shift is { } clear )
            {
                _bounds = _bounds.Translate( clear );
            }
        }

        return _bounds;
    }

    private float LabelWidth( float baseline, string label )
    {
        var options = app.StatusBarOptions;
        if ( options.ZoomPillFontSize == ZoomPillNames.DefaultFontSize && options.ZoomPillPadding == ZoomPillNames.DefaultPadding &&
             options.ZoomPillFontFamily is null )
        {
            return baseline;
        }

        var font = new TextStyle( options.ZoomPillFontFamily ?? FontNames.Sans, options.ZoomPillFontSize );
        var measured = app.TextLayout.Layout( label, font, null, app.UiText.Language ).Size.Width;

        return MathF.Max( baseline, measured + LabelInset + 2 * options.ZoomPillPadding );
    }

    private static Rect2 CornerBounds( Size2 size, BadgePosition position, float width, float height )
    {
        width = MathF.Min( width, MathF.Max( 0, size.Width - 2 * Margin ) );
        height = MathF.Min( height, MathF.Max( 0, size.Height - 2 * Margin ) );
        var left = position is BadgePosition.TopRight or BadgePosition.BottomRight ? size.Width - Margin - width : Margin;
        var top = position is BadgePosition.TopLeft or BadgePosition.TopRight ? Margin : size.Height - Margin - height;

        return new( left, top, left + width, top + height );
    }

    /// <summary>All four hit regions use the same fitted edges as their painted labels.</summary>
    private Rect2 Part( int index )
    {
        var bounds = Bounds;
        var right = index == 2 && PanShown ? _panEdges[0] : _edges[index + 1];

        return FittedPart( bounds, _edges[index], right );
    }

    private Rect2 FittedPart( Rect2 bounds, float left, float right )
    {
        var ratio = bounds.Width / _edges[^1];
        var inset = MathF.Min( app.StatusBarOptions.ZoomPillPadding, (bounds.Height - DefaultContentHeight) / 2 );
        inset = MathF.Max( 0, inset );

        return new( bounds.Left + left * ratio, bounds.Top + inset, bounds.Left + right * ratio, bounds.Bottom - inset );
    }

    private Rect2? Chip
    {
        get
        {
            if ( !app.FrozenChipVisible )
            {
                return null;
            }

            var bounds = Bounds;
            var rightCorner = app.StatusBarOptions.ZoomPillPosition is BadgePosition.TopRight or BadgePosition.BottomRight;
            var left = rightCorner ? bounds.Left - Margin - FrozenWidth : bounds.Right + Margin;
            if ( !Pill )
            {
                left = rightCorner ? bounds.Right - FrozenWidth : bounds.Left;
            }

            if ( left < Margin || left + FrozenWidth > app.Size.Width - Margin )
            {
                return null;
            }

            var height = MathF.Min( MinimumHeight, bounds.Height );
            var top = bounds.Center.Y - height / 2;

            return new( left, top, left + FrozenWidth, top + height );
        }
    }
}
