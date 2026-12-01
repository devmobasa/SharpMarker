using System.Runtime.CompilerServices;
using System.Text;

namespace SharpMarker.Configurator.Tests;

[Trait( "Category", "WindowsKnownFailure" )]
public sealed class MessageSettingsGoldenTests
{
    [Fact]
    public void MessageSettingsHaveFixedEnglishAndChineseText( )
    {
        var english = new EnglishMessageSettingsText( );
        var chinese = new SimplifiedChineseMessageSettingsText( );
        var rows = new StringBuilder( );
        foreach ( var key in english.Settings.Keys.Order( StringComparer.Ordinal ) )
        {
            var en = english.Settings[key];
            var zh = chinese.Settings[key];
            rows.AppendLine( $"{key}\t{en.Label}\t{en.Description}\t{en.Unit}\t{zh.Label}\t{zh.Description}\t{zh.Unit}".TrimEnd( ) );
        }

        foreach ( var key in english.Choices.Keys.Order( StringComparer.Ordinal ) )
        {
            rows.AppendLine( $"{key}\t{english.Choices[key]}\t{chinese.Choices[key]}" );
        }

        Verify( rows.ToString( ) );
    }

    private static void Verify( string actual, [CallerFilePath] string source = "" )
    {
        var path = Path.ChangeExtension( source, ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( actual != expected )
        {
            File.WriteAllText( Path.ChangeExtension( source, ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
