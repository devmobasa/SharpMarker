using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Tessera;

/// <summary>
/// An icon before a navigation item's caption: stroked geometry on a 16-unit grid, drawn in the item's text colour so it follows hover
/// and selection. An item without one shows its caption alone.
/// </summary>
public sealed class NavigationIcon
{
    public static readonly AttachedProperty<Geometry?> GeometryProperty =
        AvaloniaProperty.RegisterAttached<NavigationIcon, ListBoxItem, Geometry?>( PropertyNames.Geometry );

    private NavigationIcon( )
    {
    }

    public static Geometry? GetGeometry( ListBoxItem item )
    {
        ArgumentNullException.ThrowIfNull( item );

        return item.GetValue( GeometryProperty );
    }

    public static void SetGeometry( ListBoxItem item, Geometry? geometry )
    {
        ArgumentNullException.ThrowIfNull( item );

        item.SetValue( GeometryProperty, geometry );
    }
}

file static class PropertyNames
{
    internal const string Geometry = "Geometry";
}
