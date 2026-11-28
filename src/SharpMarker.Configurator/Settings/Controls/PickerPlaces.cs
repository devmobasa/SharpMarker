using System.Collections.Immutable;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>One place a position picker offers: the value the configuration writes for it, and its column and row on the screen.</summary>
/// <param name="Token">The value the setting holds for this place, such as <c>BottomRight</c>.</param>
/// <param name="Column">The place's column: left, centre or right.</param>
/// <param name="Row">The place's row: top or bottom.</param>
internal sealed record PickerPlace( string Token, int Column, int Row );

/// <summary>
/// The places the pickers offer: the four corners of the status bar and the floating badge, and the input HUD's six places along the
/// top and bottom edges. The arrow keys move between them by column and row.
/// </summary>
internal static class PickerPlaces
{
    internal const int LeftColumn = 0;

    internal const int CenterColumn = 1;

    internal const int RightColumn = 2;

    internal const int TopRow = 0;

    internal const int BottomRow = 1;

    internal static readonly PickerPlace TopLeft = new( nameof( InputHudPosition.TopLeft ), LeftColumn, TopRow );

    internal static readonly PickerPlace TopCenter = new( nameof( InputHudPosition.TopCenter ), CenterColumn, TopRow );

    internal static readonly PickerPlace TopRight = new( nameof( InputHudPosition.TopRight ), RightColumn, TopRow );

    internal static readonly PickerPlace BottomLeft = new( nameof( InputHudPosition.BottomLeft ), LeftColumn, BottomRow );

    internal static readonly PickerPlace BottomCenter = new( nameof( InputHudPosition.BottomCenter ), CenterColumn, BottomRow );

    internal static readonly PickerPlace BottomRight = new( nameof( InputHudPosition.BottomRight ), RightColumn, BottomRow );

    /// <summary>The status bar's and the floating badge's corners.</summary>
    internal static readonly ImmutableArray<PickerPlace> Corners = [TopLeft, TopRight, BottomLeft, BottomRight];

    /// <summary>The input HUD's places: left, centre and right, at the top and at the bottom.</summary>
    internal static readonly ImmutableArray<PickerPlace> Edges = [TopLeft, TopCenter, TopRight, BottomLeft, BottomCenter, BottomRight];

    internal static PickerPlace Of( BadgePosition corner ) => corner switch
    {
        BadgePosition.TopLeft => TopLeft,
        BadgePosition.TopRight => TopRight,
        BadgePosition.BottomLeft => BottomLeft,
        _ => BottomRight
    };

    internal static PickerPlace Of( InputHudPosition place ) => place switch
    {
        InputHudPosition.TopLeft => TopLeft,
        InputHudPosition.TopCenter => TopCenter,
        InputHudPosition.TopRight => TopRight,
        InputHudPosition.BottomLeft => BottomLeft,
        InputHudPosition.BottomRight => BottomRight,
        _ => BottomCenter
    };

    /// <summary>Whether <paramref name="key"/> is one of the arrow keys, which move between places.</summary>
    internal static bool IsArrow( Key key ) => key is Key.Left or Key.Right or Key.Up or Key.Down;

    /// <summary>
    /// The place an arrow key moves to from <paramref name="from"/>: the nearest place that way in the same row for Left and Right, the
    /// nearest column in the other row for Up and Down, or none at an edge.
    /// </summary>
    internal static PickerPlace? Neighbour( IReadOnlyList<PickerPlace> places, PickerPlace from, Key key ) => key switch
    {
        Key.Left => Nearest( places.Where( place => place.Row == from.Row && place.Column < from.Column ), from ),
        Key.Right => Nearest( places.Where( place => place.Row == from.Row && place.Column > from.Column ), from ),
        Key.Up => Nearest( places.Where( place => place.Row < from.Row ), from ),
        Key.Down => Nearest( places.Where( place => place.Row > from.Row ), from ),
        _ => null
    };

    private static PickerPlace? Nearest( IEnumerable<PickerPlace> candidates, PickerPlace from ) => candidates
        .OrderBy( place => Math.Abs( place.Row - from.Row ) )
        .ThenBy( place => Math.Abs( place.Column - from.Column ) )
        .FirstOrDefault( );
}
