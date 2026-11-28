using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ListTextGoldenTests
{
    [Fact]
    public void EnglishAndChineseCaptionsKeepTheirKeysTextAndPseudoTranslation( )
    {
        var rows = new StringBuilder( );
        var id = new CommandId( "edit.toggle-checkbox" );
        var english = UiText.English.Commands.Entries[id];
        var chinese = UiText.SimplifiedChinese.Commands.Entries[id];
        var pseudo = PseudoLocale.Text.Commands.Entries[id];
        Row( rows, "CommandLabel", english.Label, chinese.Label, pseudo.Label );
        Row( rows, "CommandCategory", english.Category, chinese.Category, pseudo.Category );
        Row( rows, "CommandKeywords", english.Keywords, chinese.Keywords, pseudo.Keywords );

        foreach ( var key in Enum.GetValues<TextListKey>( ) )
        {
            var en = UiText.English.CommandPanel.Lists[key];
            var zh = UiText.SimplifiedChinese.CommandPanel.Lists[key];
            Row( rows, key.ToString( ), en, zh, PseudoLocale.Text.CommandPanel.Lists[key] );
        }

        Verify( rows.ToString( ) );
    }

    private static void Row( StringBuilder rows, string key, string english, string chinese, string pseudo )
    {
        Assert.Equal( PseudoLocale.Expand( english ), pseudo );
        rows
            .Append( key )
            .Append( '\t' )
            .Append( english )
            .Append( '\t' )
            .Append( chinese )
            .Append( '\n' );
    }

    private static void Verify( string actual, [CallerFilePath] string source = "" )
    {
        var expected = File.ReadAllText( Path.ChangeExtension( source, ".verified.txt" ) );
        Assert.Equal( expected, actual );
    }
}
