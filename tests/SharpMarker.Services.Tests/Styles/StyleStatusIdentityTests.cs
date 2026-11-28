using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

public sealed class StyleStatusIdentityTests
{
    [Fact]
    public async Task StyleStatusCarriesFileErrorsAndSaveConflictsWithoutParsingDiagnostics( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-style-status-" );
        try
        {
            var path = Path.Combine( root.FullName, "styles.json" );
            var store = new StyleLibraryStore( path );
            var document = new StyleLibraryDocument( store );
            Assert.Equal( DocumentStatusKind.Loading, document.StatusInfo.Kind );
            await document.LoadAsync( );
            Assert.Equal( DocumentStatusKind.Loaded, document.StatusInfo.Kind );
            document.Update( library => library with { Palettes = library.Palettes.Add( new ColorPalette( "Cannot read", [new Rgba( 1, 2, 3 )] ) ) } );
            Assert.Equal( DocumentStatusKind.Unsaved, document.StatusInfo.Kind );
            Assert.False( document.StatusInfo.IsFailure );

            Assert.True( store.Save( StyleLibrary.BuiltIns ).Success );
            Assert.False( await document.SaveAsync( ) );
            Assert.Equal( DocumentStatusKind.SaveFailed, document.StatusInfo.Kind );
            Assert.Equal( SettingsError.Conflict, document.StatusInfo.Error );
            Assert.Equal( "Save failed: Conflict · edits retained", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
            Assert.True( document.Dirty );

            await File.WriteAllTextAsync( path, "{broken", TestContext.Current.CancellationToken );
            await document.ReloadAsync( discard: true );
            Assert.Equal( DocumentStatusKind.ReadFailed, document.StatusInfo.Kind );
            Assert.Equal( SettingsError.InvalidJson, document.StatusInfo.Error );
            Assert.True( document.StatusInfo.IsFailure );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
