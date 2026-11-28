using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Model;

internal static partial class StyleEdits
{
    internal static StyleLibrary SetPaletteLabel( StyleLibrary library, int palette, int color, string label ) =>
        WithPalette( library, palette, current => WithLabel( current, color, label ) );

    private static ColorPalette WithLabel( ColorPalette palette, int color, string label )
    {
        if ( !IsColor( palette, color ) )
        {
            return palette;
        }

        return palette with { Labels = FullLabels( palette ).SetItem( color, label ) };
    }

    private static ColorPalette WithoutColor( ColorPalette palette, int color )
    {
        if ( !IsColor( palette, color ) )
        {
            return palette;
        }

        return palette with { Colors = palette.Colors.RemoveAt( color ), Labels = RemovedLabel( palette, color ) };
    }

    private static ImmutableArray<string>? RemovedLabel( ColorPalette palette, int color ) =>
        palette.Labels is null ? null : FullLabels( palette ).RemoveAt( color );

    private static ImmutableArray<string>? MovedLabel( ColorPalette palette, int first, int second ) =>
        palette.Labels is null ? null : Swapped( FullLabels( palette ), first, second );

    private static ImmutableArray<string> FullLabels( ColorPalette palette )
    {
        var labels = ImmutableArray.CreateBuilder<string>( palette.Colors.Length );
        for ( var index = 0; index < palette.Colors.Length; index++ )
        {
            labels.Add( palette.Labels is { IsDefaultOrEmpty: false } stored && index < stored.Length ? stored[index] : "" );
        }

        return labels.ToImmutable( );
    }
}
