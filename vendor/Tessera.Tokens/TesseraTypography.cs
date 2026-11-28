namespace Tessera.Tokens;

/// <summary>A type size, line height in logical pixels, and numeric font weight.</summary>
public readonly record struct TextRole( double Size, double LineHeight, int Weight );

/// <summary>The shared neutral type scale; font-family resolution belongs to each frontend.</summary>
public sealed record TesseraTypography
{
    public TextRole Display { get; init; } = new( 20, 28, 700 );

    public TextRole Title { get; init; } = new( 15, 22, 500 );

    public TextRole Body { get; init; } = new( 13, 20, 400 );

    public TextRole BodyStrong { get; init; } = new( 13, 20, 500 );

    public TextRole Description { get; init; } = new( 12, 18, 400 );

    public TextRole Caption { get; init; } = new( 11, 16, 400 );

    public TextRole Overline { get; init; } = new( 11, 16, 500 );

    public TextRole Code { get; init; } = new( 12, 18, 400 );
}
