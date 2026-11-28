using System.Collections.Immutable;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

public sealed class ColorLabelStoreTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-colour-labels-" );

    private string Path => System.IO.Path.Combine( _root.FullName, "styles.json" );

    public void Dispose( ) => _root.Delete( true );

    public static TheoryData<ImmutableArray<string>?> UnlabelledLists => new( )
    {
        ( ImmutableArray<string>? ) null,
        default( ImmutableArray<string> ),
        ImmutableArray<string>.Empty,
        ImmutableArray.Create( " " )
    };

    [Theory]
    [InlineData( 2 )]
    [InlineData( 6 )]
    public void LabelsAreTrimmedAndAShorterListRoundTripsAsSchemaThree( int count )
    {
        var store = new StyleLibraryStore( Path );
        var labels = Enumerable
            .Repeat( "  ", count )
            .ToImmutableArray( )
            .SetItem( 0, "  Accent  " );
        var palette = BuiltInStyles.Palettes[0] with { Labels = labels };
        var library = StyleLibrary.BuiltIns with { Palettes = [palette] };
        var canonical = library with { Palettes = [palette with { Labels = ["Accent"] }] };
        Assert.True( StyleLibraryFingerprint.Same( canonical, library ) );
        Assert.True( store.Save( library ).Success );

        using var json = JsonDocument.Parse( File.ReadAllBytes( Path ) );
        Assert.Equal( 3, json.RootElement.GetProperty( "schemaVersion" ).GetInt32( ) );
        var read = store.Load( );
        Assert.Null( read.Error );
        Assert.Equal( ["Accent"], read.Value!.Palettes[0].Labels!.Value );
        Assert.Equal( 6, read.Value.Palettes[0].Colors.Length );
        Assert.Equal( StyleLibraryFingerprint.Canonical( library ), File.ReadAllBytes( Path ) );
    }

    [Theory]
    [MemberData( nameof( UnlabelledLists ) )]
    public void UnlabelledLibrariesKeepTheOriginalSchemaTwoBytes( ImmutableArray<string>? labels )
    {
        var store = new StyleLibraryStore( Path );
        var palette = new ColorPalette( "Deck", [new Rgba( 1, 2, 3 )], labels );
        Assert.Null( palette.Labels );
        var preset = new ToolPreset( new Guid( "11111111-1111-1111-1111-111111111111" ), "Pen", Tool.Pen,
            new Style( new Rgba( 1, 2, 3 ), 2, null, 1, LineCap.Round, LineJoin.Round ), new TextStyle( "Sans", 20 ) );
        var library = StyleLibrary.BuiltIns with { Presets = [preset], Palettes = [palette] };
        Assert.True( store.Save( library ).Success );

        const string original = """
            {"schemaVersion":2,"presets":[{"id":"11111111-1111-1111-1111-111111111111","name":"Pen","tool":"Pen","style":{"stroke":{"r":1,"g":2,"b":3,"a":255},"width":2,"fill":null,"opacity":1,"cap":"Round","join":"Round"},"text":{"family":"Sans","size":20,"weight":400,"italic":false,"align":"Left","halo":false,"background":null}}],"palettes":[{"name":"Deck","colors":[{"r":1,"g":2,"b":3,"a":255}]}],"slots":[null,null,null,null,null]}
            """;
        Assert.Equal( original, File.ReadAllText( Path ) );
        Assert.Equal( original, System.Text.Encoding.UTF8.GetString( StyleLibraryFingerprint.Canonical( library ) ) );

        File.WriteAllText( Path, original );
        var read = store.Load( );
        Assert.Null( read.Error );
        Assert.Null( read.Value!.Palettes[0].Labels );
        Assert.Equal( 2, read.Value.SchemaVersion );
    }

    [Fact]
    public async Task EquivalentLabelsLeaveTheDocumentUnchangedAndAllowReload( )
    {
        var palette = BuiltInStyles.Palettes[0] with { Labels = ["Accent"] };
        var library = StyleLibrary.BuiltIns with { Palettes = [palette] };
        var store = new StyleLibraryStore( Path );
        Assert.True( store.Save( library ).Success );
        var document = new StyleLibraryDocument( store );
        await document.LoadAsync( );

        document.Update( current => current with
        {
            Palettes = [palette with { Labels = ["  Accent  ", "", " ", "", "", ""] }]
        } );

        Assert.False( document.Dirty );
        Assert.Equal( DocumentStatusKind.Loaded, document.StatusInfo.Kind );
        Assert.True( await document.ReloadAsync( ) );
    }

    [Theory]
    [InlineData( 32, true )]
    [InlineData( 33, false )]
    public void LabelLengthIsEnforcedAtTheStoreBoundary( int length, bool accepted )
    {
        var palette = BuiltInStyles.Palettes[0] with { Labels = [new string( 'a', length )] };
        var store = new StyleLibraryStore( Path );
        Assert.Equal( accepted, store.Save( StyleLibrary.BuiltIns with { Palettes = [palette] } ).Success );
        Assert.Equal( accepted, File.Exists( Path ) );
    }

    [Fact]
    public void RemovingTheLastLabelReturnsToSchemaTwoWithoutLabels( )
    {
        var store = new StyleLibraryStore( Path );
        var palette = BuiltInStyles.Palettes[0] with { Labels = ["Accent"] };
        Assert.True( store.Save( StyleLibrary.BuiltIns with { Palettes = [palette] } ).Success );
        var loaded = store.Load( ).Value!;
        Assert.True( store.Save( loaded with { Palettes = [palette with { Labels = ImmutableArray<string>.Empty }] } ).Success );
        using var json = JsonDocument.Parse( File.ReadAllBytes( Path ) );
        Assert.Equal( 2, json.RootElement.GetProperty( "schemaVersion" ).GetInt32( ) );
        Assert.False( json.RootElement.GetProperty( "palettes" )[0].TryGetProperty( "labels", out _ ) );
    }

    [Fact]
    public void ASchemaTwoReaderRefusesALabelledFileAndLeavesItUntouched( )
    {
        var palette = BuiltInStyles.Palettes[0] with { Labels = ["Accent"] };
        Assert.True( new StyleLibraryStore( Path ).Save( StyleLibrary.BuiltIns with { Palettes = [palette] } ).Success );
        var before = File.ReadAllBytes( Path );
        var older = new SettingsFile<StyleLibrary>( Path, StyleLibraryJson.Default.StyleLibrary, library => library,
            FileOperations.Durable, StorageLimits.StyleLibraryBytes, maximumSchemaVersion: 2 );
        Assert.Equal( SettingsError.UnsupportedSchema, older.Read( ).Error );
        Assert.Equal( SettingsError.UnsupportedSchema, older.Save( StyleLibrary.BuiltIns ).Error );
        Assert.Equal( before, File.ReadAllBytes( Path ) );
    }

    [Theory]
    [InlineData( "Bad\u0001label" )]
    [InlineData( "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" )]
    public void InvalidLabelsAreRefusedOnReadAsWellAsOnWrite( string label )
    {
        var palette = BuiltInStyles.Palettes[0] with { Labels = [label] };
        var library = StyleLibrary.BuiltIns with { SchemaVersion = 3, Palettes = [palette] };
        var store = new StyleLibraryStore( Path );
        Assert.False( store.Save( library ).Success );
        File.WriteAllBytes( Path, JsonSerializer.SerializeToUtf8Bytes( library, StyleLibraryJson.Default.StyleLibrary ) );
        Assert.Equal( SettingsError.InvalidJson, store.Load( ).Error );
    }
}
