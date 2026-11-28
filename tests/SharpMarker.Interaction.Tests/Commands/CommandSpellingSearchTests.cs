using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Labels spell colour and centre the British way; the palette and Help still find them by the American spelling.</summary>
public sealed class CommandSpellingSearchTests
{
    [Theory]
    [InlineData( "color", CommandIds.AppOpenConfiguratorPresets )]
    [InlineData( "color presets", CommandIds.AppOpenConfiguratorPresets )]
    [InlineData( "color red", CommandIds.StyleSetColorRed )]
    [InlineData( "color: red", CommandIds.StyleSetColorRed )]
    [InlineData( "note color: yellow", CommandIds.NoteColorYellow )]
    [InlineData( "pick color", CommandIds.StylePickScreenColor )]
    [InlineData( "next color palette", CommandIds.StyleChoosePalette )]
    public void ThePaletteFindsABritishLabelByTheAmericanSpelling( string query, string id )
    {
        var scenario = Scenario.Start( );

        Assert.Contains( scenario.App.Commands.Search( query ), command => command.Id.Value == id );
    }

    [Theory]
    [InlineData( "color", CommandIds.AppOpenConfiguratorPresets )]
    [InlineData( "color: red", CommandIds.StyleSetColorRed )]
    public void TheChinesePaletteFindsItByTheAmericanSpellingToo( string query, string id )
    {
        var scenario = Scenario.Start( uiText: UiText.SimplifiedChinese );

        Assert.Contains( scenario.App.Commands.Search( query ), command => command.Id.Value == id );
    }

    [Theory]
    [InlineData( "color", "Pick colour from screen" )]
    [InlineData( "color: red", "Colour: Red" )]
    public void HelpFindsAColourCommandByTheAmericanSpelling( string query, string label )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.ToggleHelp )
            .Text( query );

        Assert.Contains( label, scenario.DisplayText( ) );
    }
}
