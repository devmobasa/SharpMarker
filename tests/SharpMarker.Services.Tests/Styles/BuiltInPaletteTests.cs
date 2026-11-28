using System.Text.Json;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

public sealed class BuiltInPaletteTests
{
    [Fact]
    public void TheWayscriber09PaletteKeepsElevenLabelledEntriesAndTheDefaultKeepsItsSixColours( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-builtin-palettes-" );
        try
        {
            var store = new StyleLibraryStore( Path.Combine( root.FullName, "styles.json" ) );
            var library = store.Load( ).Value!;
            var original = library.Palettes[0];
            Assert.Equal( "Wayscriber", original.Name );
            Assert.Equal( 6, original.Colors.Length );
            Assert.Equal( new Rgba( 255, 64, 64 ), original.Colors[0] );
            var wayscriber = library.Palettes[1];
            Assert.Equal( "Wayscriber 0.9", wayscriber.Name );
            Assert.Equal( 11, wayscriber.Colors.Length );
            Assert.Equal( ["Red", "Green", "Blue", "Yellow", "Orange", "Pink", "White", "Black", "Cyan", "Purple", "Gray"], wayscriber.Labels );
            Assert.Equal( new Rgba( 0, 255, 255 ), wayscriber.Colors[8] );
            Assert.Equal( new Rgba( 153, 102, 204 ), wayscriber.Colors[9] );
            Assert.Equal( new Rgba( 102, 102, 102 ), wayscriber.Colors[10] );
            Assert.Equal<Rgba>( QuickColorSlots.Shipped, wayscriber.Colors.Take( 8 ) );
            Assert.True( store.Save( library ).Success );

            using var json = JsonDocument.Parse( File.ReadAllBytes( store.WritePath ) );
            Assert.Equal( 3, json.RootElement.GetProperty( "schemaVersion" ).GetInt32( ) );
            var restored = store.Load( ).Value!.Palettes[1];
            Assert.Equal( wayscriber.Labels, restored.Labels );
            Assert.Equal<Rgba>( wayscriber.Colors, restored.Colors );

            // Existing libraries stay their own libraries; Settings explicitly adds a built-in without replacing their colours.
            Assert.True( store.Save( library with { Palettes = [original] } ).Success );
            Assert.Equal( "Wayscriber", Assert.Single( store.Load( ).Value!.Palettes ).Name );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
