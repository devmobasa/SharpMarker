namespace SharpMarker.Domain;

/// <summary>
/// What shows behind a page's drawings: the live desktop, a board's colour and paper, or a picture over its underlay. It is worked out from the page's
/// board and what the page stores, and never stored itself, so drawing, exports and checks such as "is this a board" all read the same answer.
/// </summary>
public sealed record Backdrop( Rgba? Color, ImageBackground? Picture )
{
    /// <summary>Nothing is painted behind the drawings: the desktop shows through, or a frozen copy of it.</summary>
    public static Backdrop Live { get; } = new( null, null );

    /// <summary>The paper over the colour: a board's, also under a picture that takes the board's colour, and plain otherwise.</summary>
    public Paper Paper { get; init; } = Paper.Plain;

    public bool IsLive => Color is null && Picture is null;

    /// <summary>The board's colour when this is a board, a colour without a picture; otherwise null.</summary>
    public Rgba? Board => Picture is null ? Color : null;

    /// <summary>
    /// What a page shows on a board that looks like <paramref name="look"/>: the board itself, unless the page keeps an override from before
    /// boards or is a picture, whose underlay is its own or else the board's colour.
    /// </summary>
    public static Backdrop Of( BoardLook look, Background background ) => background switch
    {
        InheritBackground => look.Color is { } color ? new( color, null ) { Paper = look.Paper } : Live,
        BoardBackground board => new( board.Color, null ),
        ImageBackground { Underlay: null } image when look.Color is { } color => new( color, image ) { Paper = look.Paper },
        ImageBackground image => new( image.Underlay, image ),
        _ => Live
    };
}

public static class Backdrops
{
    /// <summary>What a page of this document shows behind its drawings.</summary>
    public static Backdrop BackdropOf( this Document document, Scene page ) => Backdrop.Of( document.BoardOf( page )
        .Look, page.Background );

    /// <summary>
    /// Whether a page has nothing drawn, no picture and plain paper, so its page in an export would be blank; a sheet of grid paper is worth
    /// printing as it is.
    /// </summary>
    public static bool IsBlank( this Document document, Scene page ) => page.Shapes.IsEmpty &&
                                                                        document.BackdropOf( page ) is
                                                                        {
                                                                            Picture: null,
                                                                            Paper.Kind: PaperKind.Plain
                                                                        };
}
