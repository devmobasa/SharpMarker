namespace SharpMarker.Domain;

/// <summary>The pattern printed on a board, as on Wayscriber's boards: none, squares, dots, ruled lines, or an isometric grid.</summary>
public enum PaperKind
{
    Plain, Grid, Dots, Lines, IsometricLines, IsometricDots
}

/// <summary>A board's paper: its pattern and the distance between its lines or dots, in logical pixels.</summary>
public sealed record Paper( PaperKind Kind, int Spacing )
{
    public const int MinSpacing = 8;

    public const int MaxSpacing = 200;

    public const int DefaultSpacing = 40;

    public static Paper Plain { get; } = new( PaperKind.Plain, DefaultSpacing );

    public bool IsValid => Enum.IsDefined( Kind ) && Spacing is >= MinSpacing and <= MaxSpacing;
}
