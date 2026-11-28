using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Interaction.Localization;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ResultTextTests
{
    [Fact]
    public void ResultButtonsHaveEnglishChineseAndOnePseudoTransform( )
    {
        var rows = new StringBuilder( );
        foreach ( var key in Enum.GetValues<ResultTextKey>( ) )
        {
            var english = UiText.English.Feedback.Results[key];
            var chinese = UiText.SimplifiedChinese.Feedback.Results[key];
            Assert.Equal( PseudoLocale.Expand( english ), PseudoLocale.Text.Feedback.Results[key] );
            rows.Append( key ).Append( '\t' ).Append( english ).Append( '\t' ).Append( chinese ).Append( '\n' );
        }

        Verify( rows.ToString( ) );
    }

    private static void Verify( string actual, [CallerFilePath] string source = "" )
    {
        var path = Path.ChangeExtension( source, ".verified.txt" );
        var expected = File.ReadAllText( path );
        if ( expected != actual )
        {
            File.WriteAllText( Path.ChangeExtension( source, ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
