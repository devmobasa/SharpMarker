using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>Shows the stored or rendered colours of a gallery card.</summary>
internal sealed class ColorSwatchStrip : WrapPanel
{
    internal const string SwatchName = "gallery_swatch";

    private const double SwatchSize = 14;

    internal ColorSwatchStrip( )
    {
        ItemSpacing = CompanionTheme.Unit / 2;
        LineSpacing = CompanionTheme.Unit / 2;
    }

    internal void Show( IEnumerable<Rgba> colors )
    {
        var index = 0;
        foreach ( var color in colors )
        {
            var dot = index < Children.Count ? ( Border ) Children[index] : AddSwatch( );
            var shown = Color.FromArgb( color.A, color.R, color.G, color.B );
            if ( dot.Background is not ISolidColorBrush brush || brush.Color != shown )
            {
                dot.Background = new SolidColorBrush( shown );
            }

            index++;
        }

        if ( index < Children.Count )
        {
            Children.RemoveRange( index, Children.Count - index );
        }

        IsVisible = index > 0;
    }

    private Border AddSwatch( )
    {
        var dot = new Border
        {
            Name = SwatchName,
            Width = SwatchSize,
            Height = SwatchSize,
            CornerRadius = new CornerRadius( SwatchSize / 2 ),
            BorderThickness = new Thickness( 1 ),
            BorderBrush = CompanionTheme.Brushes.BorderStrong
        };

        Children.Add( dot );

        return dot;
    }
}
