using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator.Tests;

internal static class SelectedTextAssertions
{
    internal static void Selected( string? value ) => Assert.StartsWith( "[!! ", value, StringComparison.Ordinal );

    internal static IEnumerable<string> Labels( Control root ) => root
        .GetSelfAndVisualDescendants( )
        .OfType<Control>( )
        .Where( control => control.IsEffectivelyVisible )
        .SelectMany( Values )
        .Where( value => !string.IsNullOrWhiteSpace( value ) )
        .Cast<string>( );

    private static IEnumerable<string?> Values( Control control ) =>
    [
        control is TextBlock block ? block.Text : null,
        control is ContentControl { Content: string value } ? value : null,
        control is TextBox box ? box.PlaceholderText : null,
        ToolTip.GetTip( control ) as string,
        AutomationProperties.GetName( control ),
        AutomationProperties.GetHelpText( control )
    ];
}
