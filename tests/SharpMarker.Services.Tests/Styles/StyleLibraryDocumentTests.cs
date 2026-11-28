using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

public sealed class StyleLibraryDocumentTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-style-document-" );

    private string Path => System.IO.Path.Combine( _root.FullName, "styles.json" );

    public void Dispose( ) => _root.Delete( true );

    private static StyleLibrary WithPalette( StyleLibrary library, string name ) =>
        library with { Palettes = library.Palettes.Add( new ColorPalette( name, [new Rgba( 1, 2, 3 )] ) ) };

    private static StyleLibrary WithoutPalette( StyleLibrary library, string name ) =>
        library with { Palettes = library.Palettes.RemoveAll( palette => palette.Name == name ) };

    private async Task<StyleLibraryDocument> Loaded( )
    {
        var document = new StyleLibraryDocument( new StyleLibraryStore( Path ) );
        await document.LoadAsync( );

        return document;
    }

    [Fact]
    public async Task AMissingFileLoadsTheBuiltInsAndSavesThemOnRequest( )
    {
        var document = await Loaded( );

        Assert.False( document.Dirty );
        Assert.False( document.BrokenFile );
        Assert.Equal( "Loaded", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
        Assert.Equal( Path, document.WritePath );

        document.Update( library => WithPalette( library, "Deck" ) );

        Assert.True( await document.SaveAsync( ) );
        Assert.Contains( "Deck", new StyleLibraryStore( Path ).Load( ).Value!.Palettes.Select( palette => palette.Name ) );
    }

    [Fact]
    public async Task AnEditUndoneByHandLeavesTheDocumentClean( )
    {
        var document = await Loaded( );

        document.Update( library => WithPalette( library, "Deck" ) );

        Assert.True( document.Dirty );
        Assert.Equal( "Unsaved edits", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );

        document.Update( library => WithoutPalette( library, "Deck" ) );

        Assert.False( document.Dirty );
    }

    [Fact]
    public async Task ADirtyCheckSerializesNothing( )
    {
        var document = await Loaded( );
        document.Update( library => WithPalette( library, "Deck" ) );
        Assert.True( document.Dirty );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var check = 0; check < 100; check++ )
        {
            Assert.True( document.Dirty );
        }

        Assert.Equal( 0, GC.GetAllocatedBytesForCurrentThread( ) - before );
    }

    [Fact]
    public async Task ASaveMakesTheDocumentCleanAndAnotherSaveSucceedsAgainstTheNewVersion( )
    {
        var document = await Loaded( );
        document.Update( library => WithPalette( library, "One" ) );

        Assert.True( await document.SaveAsync( ) );
        Assert.False( document.Dirty );

        document.Update( library => WithPalette( library, "Two" ) );

        Assert.True( await document.SaveAsync( ) );
        Assert.Equal( "Saved", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
    }

    [Fact]
    public async Task AStaleSaveKeepsTheEditsAndNeverOverwritesTheNewerFile( )
    {
        var document = await Loaded( );
        var other = StyleLibrary.BuiltIns with { Palettes = [.. StyleLibrary.BuiltIns.Palettes, new ColorPalette( "Other", [new Rgba( 9, 9, 9 )] )] };
        Assert.True( new StyleLibraryStore( Path ).Save( other ).Success );
        document.Update( library => WithPalette( library, "Mine" ) );

        Assert.False( await document.SaveAsync( ) );

        Assert.True( document.SaveConflict );
        Assert.True( document.Dirty );
        Assert.Contains( "Conflict", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
        Assert.Contains( "Mine", document.Library.Palettes.Select( palette => palette.Name ) );
        Assert.Contains( "Other", new StyleLibraryStore( Path ).Load( ).Value!.Palettes.Select( palette => palette.Name ) );
    }

    [Fact]
    public async Task DiscardingAfterAConflictReloadsTheNewerFile( )
    {
        var document = await Loaded( );
        Assert.True( new StyleLibraryStore( Path ).Save( WithPalette( StyleLibrary.BuiltIns, "Other" ) ).Success );
        document.Update( library => WithPalette( library, "Mine" ) );
        Assert.False( await document.SaveAsync( ) );

        Assert.False( await document.ReloadAsync( ) );
        Assert.True( await document.ReloadAsync( discard: true ) );

        Assert.False( document.SaveConflict );
        Assert.False( document.Dirty );
        Assert.Contains( "Other", document.Library.Palettes.Select( palette => palette.Name ) );
        Assert.DoesNotContain( "Mine", document.Library.Palettes.Select( palette => palette.Name ) );
    }

    [Fact]
    public async Task OverwritingAfterAConflictPublishesTheEdits( )
    {
        var document = await Loaded( );
        Assert.True( new StyleLibraryStore( Path ).Save( WithPalette( StyleLibrary.BuiltIns, "Other" ) ).Success );
        document.Update( library => WithPalette( library, "Mine" ) );
        Assert.False( await document.SaveAsync( ) );

        Assert.True( await document.SaveAsync( overwrite: true ) );

        Assert.False( document.SaveConflict );
        Assert.False( document.Dirty );
        var names = new StyleLibraryStore( Path ).Load( ).Value!.Palettes.Select( palette => palette.Name );
        Assert.Contains( "Mine", names );
        Assert.DoesNotContain( "Other", names );
    }

    [Fact]
    public async Task ABrokenFileIsReportedAndOnlyReplacedOnRequest( )
    {
        const string Broken = "{ not json";
        File.WriteAllText( Path, Broken );
        var document = await Loaded( );

        Assert.True( document.BrokenFile );
        Assert.Contains( "replace explicitly", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );

        document.Update( library => WithPalette( library, "Deck" ) );

        Assert.False( await document.SaveAsync( ) );
        Assert.Contains( "Replace the broken file", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
        Assert.Equal( Broken, File.ReadAllText( Path ) );

        Assert.True( await document.SaveAsync( replaceBrokenFile: true ) );

        Assert.False( document.BrokenFile );
        Assert.Contains( "Deck", new StyleLibraryStore( Path ).Load( ).Value!.Palettes.Select( palette => palette.Name ) );
    }

    [Fact]
    public async Task ASchemaFromANewerAppIsNeverReplaced( )
    {
        var future = "{\"schemaVersion\":99}";
        File.WriteAllText( Path, future );
        var document = await Loaded( );
        document.Update( library => WithPalette( library, "Deck" ) );

        Assert.False( await document.SaveAsync( replaceBrokenFile: true ) );

        Assert.Contains( "newer schema", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
        Assert.Equal( future, File.ReadAllText( Path ) );
    }

    [Fact]
    public async Task AValidationFailureIsAStatusMessageAndTheFileIsUntouched( )
    {
        Assert.True( new StyleLibraryStore( Path ).Save( StyleLibrary.BuiltIns ).Success );
        var before = File.ReadAllText( Path );
        var document = await Loaded( );
        var duplicate = document.Library.Palettes[0];

        document.Update( library => library with { Palettes = library.Palettes.Add( duplicate ) } );

        Assert.False( await document.SaveAsync( ) );

        Assert.Equal( "Invalid colour palette.", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
        Assert.True( document.Dirty );
        Assert.False( document.SaveConflict );
        Assert.Equal( before, File.ReadAllText( Path ) );
    }

    [Fact]
    public async Task ReloadingKeepsUnsavedEditsUnlessDiscarded( )
    {
        var document = await Loaded( );
        document.Update( library => WithPalette( library, "Mine" ) );

        Assert.False( await document.ReloadAsync( ) );
        Assert.Equal( "Save or discard edits before reloading", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
        Assert.True( document.Dirty );
    }
}
