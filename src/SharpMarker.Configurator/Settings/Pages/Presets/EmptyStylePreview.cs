using Avalonia;
using Avalonia.Automation;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;

namespace SharpMarker.Configurator;

/// <summary>An empty slot keeps the same preview space, with a dashed edge instead of ink.</summary>
internal static class EmptyStylePreview
{
    private const double DashLength = 4;

    internal static Border Create( string name, string label )
    {
        var edge = new Rectangle
        {
            Stroke = CompanionTheme.Brushes.TextFaint,
            StrokeThickness = 1,
            StrokeDashArray = new AvaloniaList<double> { DashLength, DashLength },
            RadiusX = CompanionTheme.Metrics.CardRadius,
            RadiusY = CompanionTheme.Metrics.CardRadius
        };
        var text = new TextBlock
        {
            Text = label,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = CompanionTheme.Brushes.TextFaint
        };
        var placeholder = new Border
        {
            Name = name,
            Width = StylePreviewNames.SlotWidth,
            Height = StylePreviewNames.SlotHeight,
            Child = new Grid { Children = { edge, text } }
        };
        AutomationProperties.SetName( placeholder, label );

        return placeholder;
    }
}
