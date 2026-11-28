using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>
/// Command labels spell colour, centre and behaviour the British way, and each command whose label does keeps the American spelling as an
/// invariant alias, so every search finds it by either spelling.
/// </summary>
public sealed class CommandAmericanSpellingTests
{
    [Theory]
    [InlineData( "colour", "color" )]
    [InlineData( "centre", "center" )]
    public void EveryLabelWithABritishSpellingIsFoundByTheAmericanOne( string british, string american )
    {
        var commands = CommandSpecifications.All
            .Where( command => ShownLabels( command ).Contains( british, StringComparison.OrdinalIgnoreCase ) )
            .ToArray( );

        Assert.NotEmpty( commands );
        Assert.All( commands, command => Assert.Contains( american, Words( command.InvariantAliases ) ) );
    }

    [Fact]
    public void TheAliasIsAddedOnceAndOnlyWhereALabelNeedsIt( )
    {
        var presets = CommandSpecifications.ById[new( CommandIds.AppOpenConfiguratorPresets )];
        var save = CommandSpecifications.ById[new( CommandIds.SessionSaveSession )];

        Assert.Equal( "Edit presets & colours…", presets.Label );
        Assert.Equal( "color colors…", presets.InvariantAliases );
        Assert.Equal( "", save.InvariantAliases );
    }

    /// <summary>The label read "Color: Red" before, so a query typed as it was spelled, with the colon, still finds it.</summary>
    [Fact]
    public void TheAliasAlsoSpellsTheLabelsWordTheAmericanWayWithItsPunctuation( )
    {
        var red = CommandSpecifications.ById[new( CommandIds.StyleSetColorRed )];

        Assert.Equal( "Colour: Red", red.Label );
        Assert.Equal( "color color:", red.InvariantAliases );
    }

    private static string ShownLabels( CommandSpecification command ) => string.Join( ' ', command.Label, command.Toggle?.WhileOff, command.Toggle?.WhileOn );

    private static string[] Words( string text ) => text.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
}
