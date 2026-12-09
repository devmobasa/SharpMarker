using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class StatusBarSurface
{
    private const float Margin = 8;

    private const float MinimumHeight = 24;

    private const float FontLeading = 3;

    private const float MinimumTextRoom = 16;

    private const int MaximumMeasuredLabels = 256;

    private readonly Dictionary<string, float> _textWidths = new( StringComparer.Ordinal );

    private readonly List<Rect2> _layoutObstacles = [];

    private TextStyle? _measuredFont;

    private FontCatalog? _measuredCatalog;

    private string? _measuredLanguage;

    private static readonly StatusAction[] ShedOrder =
    [
        StatusAction.Palette, StatusAction.ClickHighlights, StatusAction.Toolbar, StatusAction.Board, StatusAction.Help, StatusAction.Colors,
        StatusAction.About, StatusAction.Activity
    ];

    /// <summary>Hidden items are absent before optional segments shed. All hit and paint geometry follows the final corner placement.</summary>
    private StatusVisual Layout( StatusVisual status, Size2 size, float end )
    {
        status = FitStyle( status, size );
        _layoutStyle = status;
        var segments = Segments( status );
        var separator = Measure( StatusVisual.Separator );
        var widths = segments.Select( Width ).ToList( );

        float Gap( int index ) => segments[index - 1].IsDot ? DotGap : separator;

        float Total( ) => widths.Sum( ) + Enumerable.Range( 1, Math.Max( 0, segments.Count - 1 ) ).Sum( Gap );

        var room = MathF.Max( 0, end - Margin - 2 * Inset );
        foreach ( var optional in ShedOrder )
        {
            if ( Total( ) <= room )
            {
                break;
            }

            var index = segments.FindIndex( segment => segment.Action == optional );
            if ( index >= 0 )
            {
                segments.RemoveAt( index );
                widths.RemoveAt( index );
            }
        }

        var placed = new List<(StatusSegment Segment, float X, float Width)>( );
        var separators = ImmutableArray.CreateBuilder<float>( );
        var x = Margin + Inset;
        for ( var index = 0; index < segments.Count; index++ )
        {
            var gap = index == 0 ? 0 : Gap( index );
            var left = Margin + Inset + room - (x + gap);
            if ( left < (segments[index].IsDot ? widths[index] : MinimumTextRoom) )
            {
                break;
            }

            if ( index > 0 && !segments[index - 1].IsDot )
            {
                separators.Add( x );
            }

            x += gap;
            var width = MathF.Min( widths[index], left );
            placed.Add( (segments[index], x, width) );
            x += width;
        }

        var right = MathF.Max( Margin, MathF.Min( end, x + Inset ) );
        var height = Height( status, size );
        var top = IsTop ? Margin : MathF.Max( 0, size.Height - Margin - height );
        Bounds = new( Margin, top, right, MathF.Min( size.Height, top + height ) );
        var horizontal = IsRight ? end - right : 0;
        var shift = StackInSharedCorner( new( horizontal, 0 ) );
        shift = ClearToolbar( shift, size );
        Bounds = Bounds.Translate( shift );
        var parts = Parts( placed, top, height, shift );
        if ( status.ReleaseCue is { } cue && !parts.IsEmpty && app.WaitingMessages == 0 && PlaceReleaseCue( cue, size ) is { } part )
        {
            parts = IsRight ? parts.Insert( 0, part ) : parts.Add( part );
        }

        return status with { Parts = parts, Separators = [.. separators.Select( left => left + shift.X )] };
    }

    /// <summary>The cue can wait until its caption fits beside the existing controls.</summary>
    internal bool FitsReleaseCue( ) => Placed( ) is not null && ReleaseCueRoom( app.Size ) >= Measure( StatusFormat.ReleaseCueCaption( app.UiText ) );

    private StatusPart? PlaceReleaseCue( string cue, Size2 size )
    {
        var width = MathF.Min( Measure( cue ), ReleaseCueRoom( size ) );
        if ( width < Measure( StatusFormat.ReleaseCueCaption( app.UiText ) ) )
        {
            return null;
        }

        // Extend inward from the anchored edge, keeping the original controls and their hit rectangles in place.
        var x = IsRight ? Bounds.Left - Inset - width : Bounds.Right + Inset;
        var hit = new Rect2( x, Bounds.Top, x + width, Bounds.Bottom );
        Bounds = Bounds.Union( new( hit.Left - Inset, hit.Top, hit.Right + Inset, hit.Bottom ) );

        return new( new( cue, StatusAction.WhatsNew ), x, width, hit );
    }

    private float ReleaseCueRoom( Size2 size )
    {
        var left = IsRight ? Margin : Bounds.Right;
        var right = IsRight ? Bounds.Left : size.Width - Margin;
        foreach ( var obstacle in _layoutObstacles )
        {
            if ( obstacle.Top >= Bounds.Bottom || obstacle.Bottom <= Bounds.Top )
            {
                continue;
            }

            if ( IsRight && obstacle.Left < right )
            {
                left = MathF.Max( left, obstacle.Right );
            }
            else if ( !IsRight && obstacle.Right > left )
            {
                right = MathF.Min( right, obstacle.Left );
            }
        }

        return right - left - 2 * Inset;
    }

    private bool IsTop => app.StatusBarOptions.StatusBarPosition is BadgePosition.TopLeft or BadgePosition.TopRight;

    private bool IsRight => app.StatusBarOptions.StatusBarPosition is BadgePosition.TopRight or BadgePosition.BottomRight;

    private Vector2 StackInSharedCorner( Vector2 shift )
    {
        if ( app.StatusBarOptions.StatusBarPosition != app.StatusBarOptions.ZoomPillPosition || app.StatusBandBounds is not { } band )
        {
            return shift;
        }

        var vertical = IsTop ? band.Bottom + Margin - Bounds.Top : band.Top - Margin - Bounds.Bottom;

        return new( shift.X, vertical );
    }

    private Vector2 ClearToolbar( Vector2 shift, Size2 size )
    {
        var obstacles = _layoutObstacles;
        obstacles.Clear( );
        if ( app.ToolbarBounds is { } toolbar )
        {
            obstacles.Add( toolbar.Inflate( Margin ) );
        }

        if ( app.StatusBandBounds is { } band )
        {
            obstacles.Add( band.Inflate( Margin ) );
        }

        return PanelPlacement.Clear( Bounds, shift, obstacles, size, false ) ?? shift;
    }

    private static StatusVisual FitStyle( StatusVisual status, Size2 size )
    {
        var extent = MathF.Max( 1, MathF.Min( size.Width, size.Height ) - 2 * Margin );
        if ( status.TextStyle.Size <= extent && status.Padding <= extent / 4 && status.DotRadius <= extent / 2 )
        {
            return status;
        }


        return status with
        {
            TextStyle = status.TextStyle with { Size = MathF.Min( status.TextStyle.Size, extent ) },
            Padding = MathF.Min( status.Padding, extent / 4 ),
            DotRadius = MathF.Min( status.DotRadius, extent / 2 )
        };
    }

    private static float Height( StatusVisual status, Size2 size )
    {
        var content = MathF.Max( status.TextStyle.Size + FontLeading, 2 * status.DotRadius );

        return MathF.Min( MathF.Max( MinimumHeight, content + status.Padding ), MathF.Max( 0, size.Height - 2 * Margin ) );
    }

    private static List<StatusSegment> Segments( StatusVisual status )
    {
        var segments = new List<StatusSegment>( );
        foreach ( var segment in status.Segments )
        {
            if ( segment.Action == StatusAction.WaitingMessages )
            {
                segments.Add( segment );
            }
        }

        if ( status.Notice is { } notice )
        {
            segments.Add( new( notice ) );
        }

        foreach ( var segment in status.Segments )
        {
            if ( segment.Action != StatusAction.WaitingMessages )
            {
                segments.Add( segment );
            }
        }

        if ( segments.Count == 0 && status.Text.Length > 0 )
        {
            segments.Add( new( status.Text ) );
        }

        return segments;
    }

    private ImmutableArray<StatusPart> Parts( List<(StatusSegment Segment, float X, float Width)> placed, float top, float height, Vector2 shift )
    {
        var parts = ImmutableArray.CreateBuilder<StatusPart>( placed.Count );
        for ( var index = 0; index < placed.Count; index++ )
        {
            var (segment, start, width) = placed[index];
            var from = index == 0 ? Bounds.Left : (placed[index - 1].X + placed[index - 1].Width + start) / 2 + shift.X;
            var to = index == placed.Count - 1 ? Bounds.Right : (start + width + placed[index + 1].X) / 2 + shift.X;
            parts.Add( new( segment, start + shift.X, width, new( from, top + shift.Y, to, top + height + shift.Y ) ) );
        }

        return parts.MoveToImmutable( );
    }

    private float Width( StatusSegment segment ) => segment.IsDot ? segment.Color is null ? BulletWidth : DotWidth : Measure( segment.Label );

    private float Measure( string text )
    {
        var font = _layoutStyle?.TextStyle ?? StatusVisual.Font;
        if ( _measuredFont != font || _measuredLanguage != app.UiText.Language ||
             !ReferenceEquals( _measuredCatalog, app.Fonts ) || _textWidths.Count >= MaximumMeasuredLabels )
        {
            _measuredLanguage = app.UiText.Language;
            _measuredFont = font;
            _measuredCatalog = app.Fonts;
            _textWidths.Clear( );
        }

        if ( _textWidths.TryGetValue( text, out var width ) )
        {
            return width;
        }

        width = MathF.Ceiling( app.TextLayout.Layout( text, font, null, app.UiText.Language ).Size.Width );
        _textWidths.Add( text, width );

        return width;
    }
}
