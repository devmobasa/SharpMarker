namespace SharpMarker.Domain;

/// <summary>The board colours Wayscriber names: the built-in boards' and the board editor's presets.</summary>
public static class BoardColors
{
    public static Rgba Whiteboard { get; } = new( 248, 249, 252 );

    public static Rgba Blackboard { get; } = new( 12, 13, 16 );

    public static Rgba Cream { get; } = new( 250, 245, 232 );

    public static Rgba Slate { get; } = new( 44, 52, 64 );

    public static Rgba Chalk { get; } = new( 36, 74, 56 );

    public static Rgba Blueprint { get; } = new( 22, 64, 128 );

    public static Rgba Cork { get; } = new( 198, 160, 118 );

    /// <summary>The colours the board editor offers, in its order, with their names.</summary>
    public static IReadOnlyList<(string Name, Rgba Color)> Presets { get; } =
    [
        (DomainText.ColorCaptions.White, Whiteboard), (DomainText.ColorCaptions.Cream, Cream), (DomainText.ColorCaptions.Black,
             Blackboard), (DomainText.ColorCaptions.Slate, Slate), (DomainText.ColorCaptions.ChalkGreen, Chalk),
                  (DomainText.ColorCaptions.Blueprint, Blueprint),
        (DomainText.ColorCaptions.Cork, Cork)
    ];
}
