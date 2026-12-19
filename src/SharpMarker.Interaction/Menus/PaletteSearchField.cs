using SharpMarker.Domain;

namespace SharpMarker.Interaction.Menus;

/// <summary>
/// Where the palette's search field draws its parts: a filled plate inside the header, then at its start the open step's chip or a
/// magnifier, the query, and at its end a clear button that shows once something is typed. The surface lays the field out and judges
/// clicks on the clear button with the same rectangles the painter draws.
/// </summary>
public static class PaletteSearchField
{
    /// <summary>The space between the header's edges and the field's plate.</summary>
    public const float InsetX = 8;

    public const float InsetY = 4;

    /// <summary>The square at the plate's start that holds the magnifier.</summary>
    public const float IconSlot = 30;

    /// <summary>The square at the plate's end that holds the clear button.</summary>
    public const float ClearSlot = 28;

    /// <summary>The step's chip sits this far inside the plate, so the plate frames it.</summary>
    public const float ChipInset = 3;

    /// <summary>The space between the chip and the query.</summary>
    public const float ChipGap = 8;

    /// <summary>The plate, which keeps at least no width at all when the header is narrower than its insets.</summary>
    public static Rect2 Plate( Rect2 header )
    {
        var left = header.Left + InsetX;

        return new( left, header.Top + InsetY, MathF.Max( left, header.Right - InsetX ), header.Bottom - InsetY );
    }

    /// <summary>The step's chip, <paramref name="width"/> wide, at the plate's start.</summary>
    public static Rect2 Chip( Rect2 header, float width )
    {
        var plate = Plate( header );

        return new( plate.Left + ChipInset, plate.Top + ChipInset, plate.Left + ChipInset + width, plate.Bottom - ChipInset );
    }

    /// <summary>The query's box: after the chip, or after the magnifier when no step is open, and before the clear button.</summary>
    public static Rect2 Text( Rect2 header, float chipWidth )
    {
        var plate = Plate( header );
        var left = chipWidth > 0 ? Chip( header, chipWidth ).Right + ChipGap : plate.Left + IconSlot;

        return new( left, header.Top, MathF.Max( left, plate.Right - ClearSlot ), header.Bottom );
    }

    public static Rect2 Clear( Rect2 header )
    {
        var plate = Plate( header );

        return new( MathF.Max( plate.Left, plate.Right - ClearSlot ), plate.Top, plate.Right, plate.Bottom );
    }

    /// <summary>The point is on the clear button, which shows only while the query holds text.</summary>
    internal static bool IsOnClearButton( Rect2 header, Point2 point, bool clearable ) => clearable && Clear( header ).Contains( point );

    /// <summary>
    /// The cursor over the header: a pointing hand on the clear button while it shows, the text cursor on the rest of the plate, and the
    /// usual arrow elsewhere or on a panel without a field.
    /// </summary>
    internal static string Cursor( Rect2 header, Point2 point, bool hasField, bool clearable )
    {
        if ( hasField && IsOnClearButton( header, point, clearable ) )
        {
            return CursorNames.Pointer;
        }

        if ( hasField && Plate( header ).Contains( point ) )
        {
            return CursorNames.Text;
        }

        return CursorNames.Default;
    }
}

/// <summary>The pointer shapes the search field asks for.</summary>
file static class CursorNames
{
    internal const string Pointer = "pointer";

    internal const string Text = "text";

    internal const string Default = "default";
}
