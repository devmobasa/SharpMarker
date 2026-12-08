using SharpMarker.Config;
using SharpMarker.Interaction.Menus;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PaletteCommandLabelTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void EveryStepUsesTheCatalogLabelAndShowsItsChevronSeparately( bool chinese )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( uiText: text );
        var theme = s.App.Commands.Get( PaletteCommandNames.Theme );
        var steps = s.App.Commands.All.Where( command => PaletteCommands.StepKind( command.Name ) is not null ||
            command.Name is CommandNames.OpenFontPicker or CommandNames.RenameBoard or CommandNames.RenameScene or CommandNames.OpenSessionPanel );

        s.Command( CommandNames.OpenCommandPalette ).Text( theme.Label );

        Assert.All( steps, command => Assert.EndsWith( "…", command.Label, StringComparison.Ordinal ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Opens: true } row && row.Label == theme.Label );
    }
}
