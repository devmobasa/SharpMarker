using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// Every edit the Presets &amp; colours page makes to a style library, as a pure function of the library: the page only picks which one
/// to apply. An index that no longer names anything leaves the library as it was, so a stale card cannot damage a reloaded library.
/// </summary>
internal static partial class StyleEdits
{
    private const string NewPaletteName = "Palette ";

    private const int FirstNewPaletteNumber = 1;

    /// <summary>A second palette of a name is numbered from 2, as the first one is the unnumbered name.</summary>
    private const int FirstRepeatNumber = 2;

    private const string NumberSeparator = " ";

    internal static StyleLibrary RenamePalette( StyleLibrary library, int index, string name ) =>
        WithPalette( library, index, palette => palette with { Name = name } );

    internal static StyleLibrary SetPaletteColor( StyleLibrary library, int palette, int color, Rgba value ) =>
        WithPalette( library, palette, current => IsColor( current, color ) ? current with { Colors = current.Colors.SetItem( color, value ) } : current );

    internal static StyleLibrary AddPaletteColor( StyleLibrary library, int palette ) => WithPalette( library, palette, current =>
        current.Colors.Length < StyleLibraryLimits.MaximumColors ? current with { Colors = current.Colors.Add( NextColor( current ) ) } : current );

    internal static StyleLibrary RemovePaletteColor( StyleLibrary library, int palette, int color ) =>
        WithPalette( library, palette, current => WithoutColor( current, color ) );

    internal static StyleLibrary MovePaletteColor( StyleLibrary library, int palette, int color, int step ) =>
        WithPalette( library, palette, current => IsColor( current, color ) && IsColor( current, color + step )
            ? current with { Colors = Swapped( current.Colors, color, color + step ), Labels = MovedLabel( current, color, color + step ) }
            : current );

    /// <summary>A palette named Palette N under the first number no palette uses, holding the built-in colours.</summary>
    internal static StyleLibrary AddPalette( StyleLibrary library )
    {
        if ( library.Palettes.Length >= StyleLibraryLimits.MaximumPalettes )
        {
            return library;
        }

        var names = library
            .Palettes.Select( palette => palette.Name )
            .ToHashSet( StringComparer.Ordinal );

        var number = Enumerable
            .Range( FirstNewPaletteNumber, library.Palettes.Length + 1 )
            .First( candidate => !names.Contains( NewPaletteName + candidate.ToString( CultureInfo.InvariantCulture ) ) );

        var added = new ColorPalette( NewPaletteName + number.ToString( CultureInfo.InvariantCulture ), BuiltInStyles.Palettes[0].Colors );

        return library with { Palettes = library.Palettes.Add( added ) };
    }

    /// <summary>A palette of these colours under this name, followed by the first number that makes it unique when a palette has the name.</summary>
    internal static StyleLibrary AddPalette( StyleLibrary library, string name, ImmutableArray<Rgba> colors )
    {
        if ( library.Palettes.Length >= StyleLibraryLimits.MaximumPalettes )
        {
            return library;
        }

        var added = new ColorPalette( UniqueName( library, name ), colors );

        return library with { Palettes = library.Palettes.Add( added ) };
    }

    private static string UniqueName( StyleLibrary library, string name )
    {
        var names = library
            .Palettes.Select( palette => palette.Name )
            .ToHashSet( StringComparer.Ordinal );

        if ( !names.Contains( name ) )
        {
            return name;
        }

        var number = Enumerable
            .Range( FirstRepeatNumber, library.Palettes.Length + 1 )
            .First( candidate => !names.Contains( Numbered( name, candidate ) ) );

        return Numbered( name, number );
    }

    /// <summary>Adds a named built-in without replacing any existing palette, keeping its labels attached to its colours.</summary>
    internal static StyleLibrary AddBuiltInPalette( StyleLibrary library, ColorPalette palette )
    {
        if ( library.Palettes.Length >= StyleLibraryLimits.MaximumPalettes )
        {
            return library;
        }

        var added = palette with { Name = UniqueName( library, palette.Name ) };

        return library with { Palettes = library.Palettes.Add( added ) };
    }

    private static string Numbered( string name, int number ) => name + NumberSeparator + number.ToString( CultureInfo.InvariantCulture );

    /// <summary>Deletes a palette, never the last one.</summary>
    internal static StyleLibrary DeletePalette( StyleLibrary library, int index ) =>
        library.Palettes.Length > 1 && IsIndex( library.Palettes.Length, index ) ? library with { Palettes = library.Palettes.RemoveAt( index ) } : library;

    internal static StyleLibrary RestoreBuiltInPalettes( StyleLibrary library ) => library with { Palettes = BuiltInStyles.Palettes };

    internal static StyleLibrary SetSlotColor( StyleLibrary library, int slot, Rgba value ) =>
        WithSlot( library, slot, current => current with { Style = CalloutColor.Recolored( current.Tool, current.Style, value ) } );

    internal static StyleLibrary SetSlotWidth( StyleLibrary library, int slot, float width ) =>
        WithSlot( library, slot, current => current with { Style = current.Style with { Width = width } } );

    internal static StyleLibrary SetSlotOpacity( StyleLibrary library, int slot, float opacity ) =>
        WithSlot( library, slot, current => current with { Style = current.Style with { Opacity = Math.Clamp( opacity, 0, 1 ) } } );

    internal static StyleLibrary ClearSlot( StyleLibrary library, int slot ) =>
        IsIndex( library.Slots.Length, slot ) ? library with { Slots = library.Slots.SetItem( slot, null ) } : library;

    internal static StyleLibrary RenamePreset( StyleLibrary library, int index, string name ) =>
        WithPreset( library, index, preset => preset with { Name = name } );

    internal static StyleLibrary MovePreset( StyleLibrary library, int index, int step )
    {
        var target = index + step;
        if ( !IsIndex( library.Presets.Length, index ) || !IsIndex( library.Presets.Length, target ) )
        {
            return library;
        }

        return library with { Presets = Swapped( library.Presets, index, target ) };
    }

    /// <summary>Deletes a named preset, never the last one.</summary>
    internal static StyleLibrary DeletePreset( StyleLibrary library, int index ) =>
        library.Presets.Length > 1 && IsIndex( library.Presets.Length, index ) ? library with { Presets = library.Presets.RemoveAt( index ) } : library;

    private static Rgba NextColor( ColorPalette palette )
    {
        foreach ( var name in SettingsCatalog.ColorNames )
        {
            var color = DrawingColors.Named( name );
            if ( !palette.Colors.Contains( color ) )
            {
                return color;
            }
        }

        return palette.Colors[^1];
    }

    private static bool IsIndex( int length, int index ) => index >= 0 && index < length;

    private static bool IsColor( ColorPalette palette, int index ) => IsIndex( palette.Colors.Length, index );

    private static ImmutableArray<T> Swapped<T>( ImmutableArray<T> items, int first, int second )
    {
        var builder = items.ToBuilder( );
        (builder[first], builder[second]) = (builder[second], builder[first]);

        return builder.ToImmutable( );
    }

    private static StyleLibrary WithPalette( StyleLibrary library, int index, Func<ColorPalette, ColorPalette> change ) =>
        IsIndex( library.Palettes.Length, index ) ? library with { Palettes = library.Palettes.SetItem( index, change( library.Palettes[index] ) ) } : library;

    private static StyleLibrary WithPreset( StyleLibrary library, int index, Func<ToolPreset, ToolPreset> change ) =>
        IsIndex( library.Presets.Length, index ) ? library with { Presets = library.Presets.SetItem( index, change( library.Presets[index] ) ) } : library;

    private static StyleLibrary WithSlot( StyleLibrary library, int index, Func<PresetSlot, PresetSlot> change )
    {
        if ( !IsIndex( library.Slots.Length, index ) || library.Slots[index] is not { } slot )
        {
            return library;
        }

        return library with { Slots = library.Slots.SetItem( index, change( slot ) ) };
    }
}
