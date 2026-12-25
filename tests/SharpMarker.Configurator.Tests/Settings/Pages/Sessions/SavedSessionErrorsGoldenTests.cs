using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Every session library error with its English and Simplified Chinese text on the Saved sessions card. The file was captured while each
/// language still built its own error table, so building it once in the base class cannot change a word. An error a language lacks
/// fails here, and the pseudo locale must transform each English text exactly once.
/// </summary>
public sealed class SavedSessionErrorsGoldenTests
{
    [Fact]
    public void EveryErrorKeepsItsTextInBothLanguages( )
    {
        var english = SavedSessionsText.English;
        var chinese = SavedSessionsText.SimplifiedChinese;
        var pseudo = TransformedText.Of( SavedSessionsText.English, PseudoLocale.Expand );

        var rows = new StringBuilder( );
        foreach ( var error in Enum.GetValues<SessionLibraryError>( ) )
        {
            Assert.Equal( PseudoLocale.Expand( english.Errors[error] ), pseudo.Errors[error] );
            rows.Append( error ).Append( '\t' ).Append( english.Errors[error] ).Append( '\t' ).Append( chinese.Errors[error] ).Append( '\n' );
        }

        Verify( rows.ToString( ) );
    }

    private static void Verify( string actual, [CallerFilePath] string source = "" )
    {
        var path = Path.ChangeExtension( source, ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( Path.ChangeExtension( source, ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
