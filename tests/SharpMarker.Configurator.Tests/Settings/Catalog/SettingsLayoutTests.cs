using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator.Tests;

/// <summary>The hierarchy of a Settings page: a card's title reads as the heading of the rows below it.</summary>
public sealed class SettingsLayoutTests
{
    private static readonly string InkCard = StructureNames.CardPrefix + SettingsCatalogNames.Drawing + NameParts.Separator + StructureNames.Ink;

    [AvaloniaFact]
    public async Task ACardTitleIsNoSmallerLighterOrFainterThanTheRowLabelsItHeads( )
    {
        await SettingsWindowTests.With( ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var card = AboutWindowTests.Find<Control>( window, InkCard );
            var title = TitleAbove( card );
            var label = card
                .GetVisualDescendants( )
                .OfType<TextBlock>( )
                .First( text => text.IsEffectivelyVisible );

            Assert.True( title.FontSize >= label.FontSize, $"The title is {title.FontSize} px, its rows' labels {label.FontSize} px." );
            Assert.True( title.FontWeight > label.FontWeight, $"The title is {title.FontWeight}, its rows' labels {label.FontWeight}." );
            Assert.Same( label.Foreground, title.Foreground );

            return Task.CompletedTask;
        }, section: SettingsCatalogNames.Drawing );
    }

    /// <summary>The text block a page places directly above the panel that holds <paramref name="card"/> and its note.</summary>
    private static TextBlock TitleAbove( Control card )
    {
        var content = Assert.IsAssignableFrom<Panel>( card.Parent );
        var page = Assert.IsAssignableFrom<Panel>( content.Parent );
        var index = page.Children.IndexOf( content );

        return Assert.IsType<TextBlock>( page.Children[index - 1] );
    }
}
