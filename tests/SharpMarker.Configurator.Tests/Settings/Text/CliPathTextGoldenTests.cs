using System.Runtime.CompilerServices;
using System.Text;

namespace SharpMarker.Configurator.Tests;

public sealed class CliPathTextGoldenTests
{
    [Fact]
    public void CommandPathCaptionsKeepTheSameTextInBothLanguages( )
    {
        var english = new EnglishCliPathText( );
        var chinese = new SimplifiedChineseCliPathText( );
        var transformed = new EnglishCliPathText( static text => $"[{text}]" );
        var rows = new StringBuilder( );
        foreach ( var key in Enum.GetValues<CliPathText.Key>( ) )
        {
            Assert.Equal( $"[{english.Words[key]}]", transformed.Words[key] );
            rows.Append( $"{key}\t{english.Words[key]}\t{chinese.Words[key]}\n" );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void MissingCommandPathCaptionsFailWhenTheCatalogueIsBuilt( )
    {
        Assert.Throws<KeyNotFoundException>( ( ) => new IncompleteCliPathText( ) );
    }

    private static void Verify( string actual, [CallerFilePath] string source = "" )
    {
        var path = Path.ChangeExtension( source, ".verified.txt" );

        Assert.Equal( File.ReadAllText( path ), actual );
    }

    private sealed class IncompleteCliPathText( ) : CliPathText( new Dictionary<Key, string>( ), null );
}
