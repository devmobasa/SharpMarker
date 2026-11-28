using Avalonia.Media;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The swatch Settings draws beside each of the overlay's named drawing colours, in a colour choice and a colour field.</summary>
internal static class ColorSwatches
{
    /// <summary>The overlay's named drawing colours, as <c>DrawingColors.Named</c> paints them.</summary>
    private static readonly Dictionary<string, Color> Swatches = new( StringComparer.Ordinal )
    {
        [TokenNames.Red] = Color.FromRgb( 255, 64, 64 ),
        [PaletteNames.Green] = Color.FromRgb( 67, 217, 81 ),
        [PaletteNames.Blue] = Color.FromRgb( 64, 156, 255 ),
        [PaletteNames.Yellow] = Color.FromRgb( 255, 214, 10 ),
        [PaletteNames.Orange] = Color.FromRgb( 255, 149, 0 ),
        [PaletteNames.Pink] = Color.FromRgb( 255, 64, 255 ),
        [PaletteNames.Purple] = Color.FromRgb( 175, 82, 222 ),
        [TokenNames.White] = Color.FromRgb( 255, 255, 255 ),
        [TokenNames.Black] = Color.FromRgb( 0, 0, 0 )
    };

    /// <summary>The swatch of a named colour; a name the overlay does not paint has none.</summary>
    internal static Color Of( string name ) => Swatches.GetValueOrDefault( name, Colors.Transparent );
}
