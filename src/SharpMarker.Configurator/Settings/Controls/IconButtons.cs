using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>Small ghost buttons that hold a drawn glyph, such as the arrows and cross on a colour chip or a preset row.</summary>
internal static class IconButtons
{
    internal static readonly Geometry Left = Geometry.Parse( "M 8 2 L 4 6 L 8 10" );

    internal static readonly Geometry Right = Geometry.Parse( "M 4 2 L 8 6 L 4 10" );

    internal static readonly Geometry Up = Geometry.Parse( "M 2 8 L 6 4 L 10 8" );

    internal static readonly Geometry Down = Geometry.Parse( "M 2 4 L 6 8 L 10 4" );

    internal static readonly Geometry Cross = Geometry.Parse( "M 3 3 L 9 9 M 9 3 L 3 9" );

    internal static readonly Geometry Plus = Geometry.Parse( "M 6 2 L 6 10 M 2 6 L 10 6" );

    private const double GlyphSize = 12;

    private const double GlyphStroke = 1.5;

    /// <param name="name">Names the button.</param>
    /// <param name="glyph">What the button shows, in a 12 by 12 box.</param>
    /// <param name="label">Names the button for assistive technology and in its tooltip.</param>
    /// <param name="size">The button's width and height.</param>
    internal static Button Create( string name, Geometry glyph, string label, double size )
    {
        var button = new Button
        {
            Name = name,
            Theme = CompanionTheme.Kit.GhostButton,
            Width = size,
            Height = size,
            Padding = new Avalonia.Thickness( 0 ),
            VerticalAlignment = VerticalAlignment.Center
        };

        var icon = new Path
        {
            Data = glyph,
            Width = GlyphSize,
            Height = GlyphSize,
            Stretch = Stretch.Uniform,
            StrokeThickness = GlyphStroke,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            IsHitTestVisible = false
        };

        icon.Bind( Shape.StrokeProperty, button.GetObservable( TemplatedControl.ForegroundProperty ) );
        button.Content = icon;
        AutomationProperties.SetName( button, label );
        ToolTip.SetTip( button, label );

        return button;
    }
}
