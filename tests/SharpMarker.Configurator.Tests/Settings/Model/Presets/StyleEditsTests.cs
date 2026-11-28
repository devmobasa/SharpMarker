using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

/// <summary>The edits of the Presets &amp; colours page as pure functions of the style library.</summary>
public sealed class StyleEditsTests
{
    private static readonly StyleLibrary Library = PresetsTestHost.Seeded( );

    private static void Unchanged( StyleLibrary before, StyleLibrary after ) => Assert.True( StyleLibraryFingerprint.Same( before, after ) );

    [Fact]
    public void AnIndexThatNamesNothingLeavesTheLibraryAsItWas( )
    {
        Unchanged( Library, StyleEdits.RenamePalette( Library, 5, "x" ) );
        Unchanged( Library, StyleEdits.RemovePaletteColor( Library, 0, 9 ) );
        Unchanged( Library, StyleEdits.MovePaletteColor( Library, 0, 0, -1 ) );
        Unchanged( Library, StyleEdits.SetSlotWidth( Library, 0, 5 ) );
        Unchanged( Library, StyleEdits.SetSlotColor( Library, 9, default ) );
        Unchanged( Library, StyleEdits.ClearSlot( Library, 7 ) );
        Unchanged( Library, StyleEdits.MovePreset( Library, 0, -1 ) );
        Unchanged( Library, StyleEdits.DeletePreset( Library, 4 ) );
    }

    [Fact]
    public void TheLastPaletteAndTheLastPresetCannotBeDeleted( )
    {
        var single = Library with { Palettes = [Library.Palettes[0]] };
        Unchanged( single, StyleEdits.DeletePalette( single, 0 ) );
        Unchanged( Library, StyleEdits.DeletePreset( Library, 0 ) );
    }

    [Fact]
    public void APaletteStopsAtTheColourLimitAndTheLibraryAtThePaletteLimit( )
    {
        var full = Library;
        for ( var count = Library.Palettes[0].Colors.Length; count < StyleLibraryLimits.MaximumColors; count++ )
        {
            full = StyleEdits.AddPaletteColor( full, 0 );
        }

        Assert.Equal( StyleLibraryLimits.MaximumColors, full.Palettes[0].Colors.Length );
        Unchanged( full, StyleEdits.AddPaletteColor( full, 0 ) );

        var many = Library;
        for ( var count = 1; count < StyleLibraryLimits.MaximumPalettes; count++ )
        {
            many = StyleEdits.AddPalette( many );
        }

        Assert.Equal( StyleLibraryLimits.MaximumPalettes, many.Palettes.Length );
        Unchanged( many, StyleEdits.AddPalette( many ) );
        Assert.Null( StyleLibraryStore.Problem( many ) );
    }

    [Fact]
    public void ACalloutSlotTakesAPickedColourAsItsBadgeToo( )
    {
        var badge = new Style( new Rgba( 1, 2, 3 ), 4, new Rgba( 1, 2, 3 ), 1, LineCap.Round, LineJoin.Round );
        var slot = new PresetSlot( Tool.Callout, badge, new TextStyle( "Sans", 20 ) );
        var library = Library with { Slots = Library.Slots.SetItem( 0, slot ) };

        var edited = StyleEdits.SetSlotColor( library, 0, new Rgba( 9, 8, 7 ) );

        Assert.Equal( (new Rgba( 9, 8, 7 ), new Rgba( 9, 8, 7 )), (edited.Slots[0]!.Style.Stroke, edited.Slots[0]!.Style.Fill) );
    }

    [Fact]
    public void OpacityIsKeptWithinZeroAndOne( )
    {
        Assert.Equal( 1f, StyleEdits.SetSlotOpacity( Library, 1, 3 ).Slots[1]!.Style.Opacity );
        Assert.Equal( 0f, StyleEdits.SetSlotOpacity( Library, 1, -2 ).Slots[1]!.Style.Opacity );
    }

    [Theory]
    [InlineData( Tool.Pen, "Pen" )]
    [InlineData( Tool.ShapePen, "Shape Pen" )]
    [InlineData( Tool.ClickHighlights, "Click Highlights" )]
    public void ToolsAreNamedInWords( Tool tool, string words ) => Assert.Equal( words, ConfiguratorText.English.Presets.Tools[tool] );

    [Fact]
    public void ASlotIsListedByNumberAndTool( )
    {
        Assert.Equal( "Slot 2 · Pen", ConfiguratorText.English.Presets.Slot( 1, Library.Slots[1] ) );
        Assert.Equal( "Slot 1 · Empty", ConfiguratorText.English.Presets.Slot( 0, null ) );
    }
}
