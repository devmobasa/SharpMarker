using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

public sealed class PresetSlotStoreTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-preset-slots-" );

    private string Path => System.IO.Path.Combine( _root.FullName, "styles.json" );

    public void Dispose( ) => _root.Delete( true );

    [Fact]
    public void AllOptionsRoundTripTogetherWithNamedPresetsAndPalettes( )
    {
        var tools = ToolSettings.Create( );
        var slot = new PresetSlot( Tool.Arrow, tools.StyleFor( Tool.Arrow ), tools.Text with { Family = "Monospace", Italic = true } )
        {
            Arrow = new( ArrowStyle.Curved, ArrowHeads.Both, true, -0.5f, 44, 35 ),
            Polygon = new( PolygonGeneratorKind.Regular, 8, 0.2f ),
            Redaction = new( RedactionMode.Pixelate, RedactionAreaKind.Ellipse, 24 ),
            SmoothingPasses = 4,
            RecognitionSensitivity = 2,
            PixelEraser = true,
            StickyNote = true,
            NoteColor = new( 200, 220, 100 )
        };

        var library = StyleLibrary.BuiltIns with { Slots = [slot, null, slot with { Tool = Tool.Eraser }, null, slot with { Tool = Tool.Text }] };
        var store = new StyleLibraryStore( Path );
        Assert.True( store.Save( library ).Success );
        var read = new StyleLibraryStore( Path ).Load( );
        Assert.Null( read.Error );
        Assert.Equal( 3, read.Value!.SchemaVersion );
        Assert.Equal( library.Slots, read.Value.Slots );
        Assert.Equal( library.Presets, read.Value.Presets );
        Assert.Equal( library.Palettes[0].Colors, read.Value.Palettes[0].Colors );
        Assert.Contains( "\"schemaVersion\":3", File.ReadAllText( Path ) );
    }

    [Theory]
    [InlineData( "[]" )]
    [InlineData( "[null,null,null,null]" )]
    [InlineData( "[null,null,null,null,null,null]" )]
    [InlineData( "null" )]
    public void SchemaTwoRequiresExactlyFiveSlots( string slots )
    {
        var library = StyleLibrary.BuiltIns with { SchemaVersion = 2, Palettes = [BuiltInStyles.Palettes[0]] };
        var json = JsonSerializer.SerializeToNode( library, StyleLibraryJson.Default.StyleLibrary );
        Assert.NotNull( json );
        json["slots"] = JsonNode.Parse( slots );
        File.WriteAllText( Path, json.ToJsonString( ) );
        Assert.Equal( SettingsError.InvalidJson, new StyleLibraryStore( Path ).Load( ).Error );
    }

    [Fact]
    public void InvalidToolOptionsAreRefusedBeforePublication( )
    {
        var tools = ToolSettings.Create( );
        var slot = new PresetSlot( Tool.Arrow, tools.StyleFor( Tool.Arrow ), tools.Text );
        var invalid = new[]
        {
            slot with { Tool = ( Tool ) 999 },
            slot with { SmoothingPasses = 7 },
            slot with { RecognitionSensitivity = 5 },
            slot with { Arrow = new( HeadLength: -1 ) },
            slot with { Polygon = new( PolygonGeneratorKind.Regular, 2 ) },
            slot with { Redaction = new( Strength: 0 ) }
        };

        var store = new StyleLibraryStore( Path );
        Assert.True( store.Save( StyleLibrary.BuiltIns ).Success );
        var original = File.ReadAllBytes( Path );
        foreach ( var item in invalid )
        {
            var library = StyleLibrary.BuiltIns with { Slots = [item, null, null, null, null] };
            Assert.Equal( SettingsError.InvalidJson, store.Save( library ).Error );
            Assert.Equal( original, File.ReadAllBytes( Path ) );
        }
    }
}
