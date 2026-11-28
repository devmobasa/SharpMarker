using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

public sealed class StyleLibraryTests
{
    [Fact]
    public void PresetsAndPalettesPublishAtomicallyAndRestoreWithoutWritingDuringStartup( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-style-library-" );
        try
        {
            var path = Path.Combine( root.FullName, "styles.json" );
            var store = new StyleLibraryStore( path );
            var loaded = store.Load( );
            Assert.False( File.Exists( path ) );
            var preset = new ToolPreset( Guid.NewGuid( ), "My pen", Tool.Pen, BuiltInStyles.Presets[0].Style, new( "Sans", 22 ) );
            var palette = new ColorPalette( "Ocean", [new( 12, 100, 220, 255 )] );
            var library = loaded.Value! with { Presets = loaded.Value.Presets.Add( preset ), Palettes = loaded.Value.Palettes.Add( palette ) };
            Assert.True( store.Save( library, loaded.Version )
                .Success );

            var restored = new StyleLibraryStore( path ).Load( );
            Assert.Null( restored.Error );
            Assert.Equal( preset, restored.Value!.Presets[^1] );
            Assert.Equal<Rgba>( palette.Colors, restored.Value.Palettes[^1].Colors );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>The colour keys and the toolbar read the quick colours by position, so a saved palette keeps every slot in its place.</summary>
    [Fact]
    public void APaletteOfTwentyFourQuickColourSlotsRoundTripsInOrder( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-style-library-" );
        try
        {
            var path = Path.Combine( root.FullName, "styles.json" );
            var store = new StyleLibraryStore( path );
            var colors = Enumerable
                .Range( 0, 24 )
                .Select( index => new Rgba( ( byte ) (index * 10), 40, ( byte ) (200 - index) ) );

            var library = StyleLibrary.BuiltIns with { Palettes = [new( "Slots", [.. colors] )] };
            Assert.True( store
                .Save( library )
                .Success );

            var restored = new StyleLibraryStore( path ).Load( );

            Assert.Null( restored.Error );
            Assert.Equal<Rgba>( library.Palettes[0].Colors, restored.Value!.Palettes[0].Colors );
            Assert.Equal( new Rgba( 10, 40, 199 ), restored.Value.Palettes[0].Colors[1] );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
