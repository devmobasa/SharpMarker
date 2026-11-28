using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Command labels spell colour the British way; Settings search and the Keybindings page still find them by "color".</summary>
public sealed class AmericanSpellingSearchTests
{
    [Theory]
    [InlineData( "color", CommandIds.AppOpenConfiguratorPresets )]
    [InlineData( "color: red", CommandIds.StyleSetColorRed )]
    public void SettingsSearchFindsABritishCommandLabelByTheAmericanSpelling( string query, string id )
    {
        var results = SettingsSearch
            .Find( new AppConfig( ), query, ConfiguratorText.English )
            .SelectMany( group => group.Results );

        Assert.Contains( results, result => result.Kind == SearchKind.Command && result.Key == id );
    }

    [Theory]
    [InlineData( "color", CommandIds.AppOpenConfiguratorPresets )]
    [InlineData( "color: red", CommandIds.StyleSetColorRed )]
    public void TheKeybindingsSearchFindsItByTheAmericanSpellingToo( string query, string id )
    {
        var entries = new KeybindingEditor( new AppConfig( ) ).Query( KeybindingFilter.All, query, ConfiguratorText.English.Commands );

        Assert.Contains( entries, entry => entry.Command.Id.Value == id );
    }
}
