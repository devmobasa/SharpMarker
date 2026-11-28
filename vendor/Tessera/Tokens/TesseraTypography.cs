using Avalonia.Controls;
using Avalonia.Media;

namespace Tessera;

/// <summary>One step of the type scale: a size and line height in device-independent pixels, and a weight.</summary>
public sealed record TextRole( double Size, double LineHeight, FontWeight Weight )
{
    /// <summary>Gives <paramref name="text"/> this role's size, line height and weight.</summary>
    public T ApplyTo<T>( T text ) where T : TextBlock
    {
        text.FontSize = Size;
        text.LineHeight = LineHeight;
        text.FontWeight = Weight;

        return text;
    }
}

/// <summary>
/// The type scale. Controls and body copy share one size; hierarchy comes from weight and colour before size, and only page titles
/// step up noticeably.
/// </summary>
public sealed record TesseraTypography
{
    /// <summary>The interface font, with fallbacks. Glyphs none of them has come from the application's font fallbacks.</summary>
    public required FontFamily Family { get; init; }

    public required FontFamily Monospace { get; init; }

    /// <summary>A window or page title.</summary>
    public required TextRole Display { get; init; }

    /// <summary>A dialog's or card's title.</summary>
    public required TextRole Title { get; init; }

    /// <summary>Controls, labels and body copy.</summary>
    public required TextRole Body { get; init; }

    /// <summary><see cref="Body"/> at the medium weight: buttons, chosen items and a row's label when it needs weight.</summary>
    public required TextRole BodyStrong { get; init; }

    /// <summary>The explanation under a label.</summary>
    public required TextRole Description { get; init; }

    /// <summary>Small labels, counts and notes.</summary>
    public required TextRole Caption { get; init; }

    /// <summary>A heading above a group of items: small and heavier, in a quiet colour.</summary>
    public required TextRole Overline { get; init; }

    /// <summary>Paths, versions, identifiers and other text set in <see cref="Monospace"/>.</summary>
    public required TextRole Code { get; init; }
}
