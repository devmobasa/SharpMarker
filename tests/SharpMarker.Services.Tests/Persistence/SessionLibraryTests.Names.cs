using System.Text;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class SessionLibraryTests
{
    [Theory]
    [InlineData( false, "" )]
    [InlineData( true, "" )]
    [InlineData( false, "😀" )]
    [InlineData( true, "😀" )]
    [InlineData( false, "  " )]
    [InlineData( true, "  " )]
    public void GeneratedTargetsKeepLongNamesValidForDuplicateAndMove( bool move, string atCut )
    {
        var word = move ? "moved" : "copy";
        var name = new string( 'n', 64 );
        if ( atCut.Length > 0 )
        {
            var prefix = new string( 'n', move ? 57 : 58 );
            name = prefix + atCut + new string( 'n', move ? 5 : 4 );
        }

        var path = Saved( name, "Lecture" );
        var target = SessionLibrary.SiblingTarget( path, word );
        var library = new SessionLibrary( Catalogue );
        var result = move ? library.Move( path, target, SessionStorePolicy.Default ) : library.Duplicate( path, target, SessionStorePolicy.Default );

        Assert.True( result.Success, result.Error?.ToString( ) );
        Assert.False( result.Partial );
        var generated = Path.GetFileNameWithoutExtension( target );
        Assert.InRange( generated.Length, 1, 64 );
        Assert.EndsWith( " " + word, generated, StringComparison.Ordinal );
        Assert.DoesNotContain( "  " + word, generated, StringComparison.Ordinal );

        var utf8 = new UTF8Encoding( false, true );
        Assert.Equal( generated, utf8.GetString( utf8.GetBytes( generated ) ) );

        using var store = new SessionStore( target );
        using var loaded = store.Load( )
            .Value;

        Assert.NotNull( loaded );
        Assert.Equal( generated, loaded.Session.Info.Name );
        Assert.Single( loaded.RetainedAssets );
        Assert.Equal( !move, File.Exists( path ) );
    }
}
