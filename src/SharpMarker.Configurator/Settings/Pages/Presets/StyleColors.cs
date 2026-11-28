using Avalonia.Media;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>Moves a colour between the style library's <see cref="Rgba"/>, Avalonia's <see cref="Color"/> and the hex text of a colour field.</summary>
internal static class StyleColors
{
    internal static Color ToColor( Rgba color ) => Color.FromArgb( color.A, color.R, color.G, color.B );

    internal static Rgba ToRgba( Color color ) => new( color.R, color.G, color.B, color.A );

    internal static string Hex( Rgba color ) => ColorText.Format( ToColor( color ) );

    /// <summary>The colour a field's text names, or none while the text is not a complete colour.</summary>
    internal static Rgba? Parse( string? text ) => ColorText.Parse( text ) is { } color ? ToRgba( color ) : null;

    internal static IBrush Brush( Rgba color ) => new SolidColorBrush( ToColor( color ) );
}
