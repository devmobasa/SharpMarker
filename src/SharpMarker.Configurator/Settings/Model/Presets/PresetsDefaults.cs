using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Model;

/// <summary>How far an edited style library is from the one a fresh install has: the built-in palettes and presets, and empty slots.</summary>
internal static class PresetsDefaults
{
    /// <summary>How many things differ: the palettes as a whole, the named presets as a whole, and each slot that holds a preset.</summary>
    internal static int Count( StyleLibrary library )
    {
        var count = library.Slots.Count( slot => slot is not null );
        if ( !PalettesAreBuiltIn( library ) )
        {
            count++;
        }

        if ( !PresetsAreBuiltIn( library ) )
        {
            count++;
        }

        return count;
    }

    internal static bool PalettesAreBuiltIn( StyleLibrary library ) =>
        StyleLibraryFingerprint.Same( library, library with { Palettes = StyleLibrary.BuiltIns.Palettes } );

    private static bool PresetsAreBuiltIn( StyleLibrary library ) =>
        StyleLibraryFingerprint.Same( library, library with { Presets = StyleLibrary.BuiltIns.Presets } );
}
