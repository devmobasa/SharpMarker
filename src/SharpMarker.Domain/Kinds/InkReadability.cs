namespace SharpMarker.Domain;

/// <summary>What keeps a drawing's ink readable on any board, whatever its colour.</summary>
public enum InkKeeper
{
    /// <summary>Nothing: the ink is judged by its colour alone.</summary>
    Nothing,

    /// <summary>The ink reads anyway or is meant to be pale: text with a halo or a card, and highlighters.</summary>
    Itself,

    /// <summary>The stroke halo, while it rims this ink: pen strokes, lines, arrows, rectangles, ellipses and polygons.</summary>
    StrokeHalo
}

/// <summary>
/// Which drawings keep their ink readable on a board by themselves, for the toolbar's warning that a colour is hard to see there. The
/// shapes that take the stroke halo are the shape painter's.
/// </summary>
public static class InkReadability
{
    /// <summary>What keeps a drawing's ink readable.</summary>
    public static InkKeeper Of( Shape shape ) => shape switch
    {
        TextShape text => OfText( text.TextStyle ),
        StrokeShape { Kind: StrokeKind.Highlighter } => InkKeeper.Itself,
        StrokeShape or LineShape or ArrowShape or RectangleShape or EllipseShape or PolygonShape => InkKeeper.StrokeHalo,
        _ => InkKeeper.Nothing
    };

    /// <summary>What keeps the ink of the next drawing made with a tool readable; text takes <paramref name="text"/>.</summary>
    public static InkKeeper Of( Tool tool, TextStyle text ) => tool switch
    {
        Tool.Text => OfText( text ),
        Tool.Highlighter => InkKeeper.Itself,
        Tool.Pen or Tool.ShapePen or Tool.Line or Tool.Arrow or Tool.Rectangle or Tool.Ellipse or Tool.Polygon or Tool.Stamp => InkKeeper.StrokeHalo,
        _ => InkKeeper.Nothing
    };

    private static InkKeeper OfText( TextStyle style )
    {
        if ( style.Halo || style.Background is not null )
        {
            return InkKeeper.Itself;
        }

        return InkKeeper.Nothing;
    }
}
