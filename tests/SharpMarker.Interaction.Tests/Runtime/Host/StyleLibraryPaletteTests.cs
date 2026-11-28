using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A palette saved under a name already in the list moves to the end in place of that one. The chosen palette stays the one it was, so
/// the swatches keep their colours, and a palette saved under its own name stays chosen.
/// </summary>
public sealed class StyleLibraryPaletteTests
{
    [Fact]
    public void SavingTheChosenPaletteUnderItsOwnNameKeepsItChosen( )
    {
        var s = Start( );

        Save( s, "First" );

        Assert.Equal( ["Second", "First"], s.App.State.StyleLibrary.Palettes.Select( palette => palette.Name ) );
        Assert.Equal( "First", Chosen( s ).Name );
        Assert.Equal( new Rgba( 255, 0, 0 ), Chosen( s ).Colors[0] );
    }

    [Fact]
    public void SavingAPaletteUnderAnEarlierPalettesNameKeepsTheChosenOne( )
    {
        var s = Start( );
        s.Command( CommandNames.ChoosePalette );
        Assert.Equal( "Second", Chosen( s ).Name );

        Save( s, "First" );

        Assert.Equal( ["Second", "First"], s.App.State.StyleLibrary.Palettes.Select( palette => palette.Name ) );
        Assert.Equal( "Second", Chosen( s ).Name );
    }

    /// <summary>A library changed from outside, as from Settings, keeps the chosen palette by its name wherever it now stands.</summary>
    [Fact]
    public void ALibraryInstalledFromOutsideKeepsTheChosenPaletteByName( )
    {
        var s = Start( );
        s.Command( CommandNames.ChoosePalette );
        Assert.Equal( "Second", Chosen( s ).Name );

        var third = new ColorPalette( "Third", [.. Enumerable.Repeat( new Rgba( 0, 255, 0 ), 32 )] );
        var second = s.App.State.StyleLibrary.Palettes[1];
        s.App.ConfigureStyles( BuiltInStyles.Presets, [second, third] );

        Assert.Equal( "Second", Chosen( s ).Name );
    }

    /// <summary>A library changed from outside without the chosen palette chooses one in range.</summary>
    [Fact]
    public void ALibraryInstalledWithoutTheChosenPaletteChoosesOneThatIsThere( )
    {
        var s = Start( );
        s.Command( CommandNames.ChoosePalette );

        var third = new ColorPalette( "Third", [.. Enumerable.Repeat( new Rgba( 0, 255, 0 ), 32 )] );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [third] );

        Assert.Equal( "Third", Chosen( s ).Name );
    }

    /// <summary>Two palettes, First all red and Second all blue, with First chosen.</summary>
    private static Scenario Start( )
    {
        var s = Scenario.Start( );
        var first = new ColorPalette( "First", [.. Enumerable.Repeat( new Rgba( 255, 0, 0 ), 32 )] );
        var second = new ColorPalette( "Second", [.. Enumerable.Repeat( new Rgba( 0, 0, 255 ), 32 )] );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [first, second] );

        return s;
    }

    private static void Save( Scenario s, string name ) => s
        .Command( CommandNames.SavePalette )
        .Text( name )
        .Key( "Enter" );

    private static ColorPalette Chosen( Scenario s ) => s.App.State.StyleLibrary.Palettes[s.App.State.StyleLibrary.ChosenPalette];
}
