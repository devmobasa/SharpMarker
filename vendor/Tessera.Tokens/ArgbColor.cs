namespace Tessera.Tokens;

/// <summary>An immutable sRGB colour with straight alpha, independent of a drawing framework.</summary>
public readonly record struct ArgbColor( byte A, byte R, byte G, byte B )
{
    public static ArgbColor White => new( byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue );

    public static ArgbColor Black => new( byte.MaxValue, 0, 0, 0 );

    public static ArgbColor FromArgb( byte alpha, byte red, byte green, byte blue ) => new( alpha, red, green, blue );
}
