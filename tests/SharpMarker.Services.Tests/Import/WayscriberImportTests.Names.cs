using SharpMarker.Services.Import;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class WayscriberImportTests
{
    /// <summary>The files have hash names and the recent list holds 20, so each file carries its own name.</summary>
    [Fact]
    public void EveryImportedFileCarriesItsNameAlsoOnceTheListIsFull( )
    {
        const int sources = 25;
        for ( var index = 0; index < sources; index++ )
        {
            File.WriteAllText( Path.Combine( Source, $"lesson {index}.wayscriber-session" ), Session( 8 ) );
        }

        var result = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [Source], dryRun: false );

        Assert.Equal( sources, result.ImportedSessions );
        var expected = Enumerable.Range( 0, sources ).Select( index => $"Wayscriber: lesson {index}" );
        Assert.Equal( expected.Order( StringComparer.Ordinal ), SavedNames( ).Order( StringComparer.Ordinal ) );
    }

    [Fact]
    public void AnImportedSessionThatLeftTheListReturnsUnderItsName( )
    {
        File.WriteAllText( Path.Combine( Source, "lesson.wayscriber-session" ), Session( 8 ) );
        WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [Source], dryRun: false );
        var catalogue = new SessionCatalogue( Destination.Catalogue );
        var file = Assert.Single( catalogue.Load( ).Entries ).Entry.Path;
        Assert.True( catalogue.Remove( file ).Success );

        using var opened = new SessionOperations( catalogue: catalogue ).Open( file ).Active?.Value;

        Assert.Equal( "Wayscriber: lesson", Assert.Single( catalogue.Load( ).Entries ).Entry.DisplayName );
    }

    private IEnumerable<string> SavedNames( )
    {
        foreach ( var path in Directory.GetFiles( Destination.SessionsDirectory, "*.wayscriber" ) )
        {
            using var store = new SessionStore( path );
            using var saved = store.Load( ).Value;
            Assert.NotNull( saved );

            yield return saved.Session.Info.Name;
        }
    }
}
