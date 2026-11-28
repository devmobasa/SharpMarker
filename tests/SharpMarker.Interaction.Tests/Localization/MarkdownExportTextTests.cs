using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class MarkdownExportTextTests
{
    [Fact]
    public void EveryMarkdownCaptionAndCommandHasEnglishChineseAndOnePseudoTransform( )
    {
        var rows = new StringBuilder( );
        foreach ( var key in Enum.GetValues<MarkdownExportTextKey>( ) )
        {
            Row( rows, key.ToString( ), UiText.English.CommandPanel.MarkdownExport[key], UiText.SimplifiedChinese.CommandPanel.MarkdownExport[key],
                PseudoLocale.Text.CommandPanel.MarkdownExport[key] );
        }

        var id = new CommandId( "share.save-board-markdown" );
        var english = UiText.English.Commands.Entries[id];
        var chinese = UiText.SimplifiedChinese.Commands.Entries[id];
        var pseudo = PseudoLocale.Text.Commands.Entries[id];
        Row( rows, "CommandLabel", english.Label, chinese.Label, pseudo.Label );
        Row( rows, "CommandCategory", english.Category, chinese.Category, pseudo.Category );
        Row( rows, "CommandKeywords", english.Keywords, chinese.Keywords, pseudo.Keywords );
        Verify( rows.ToString( ) );
    }

    private static void Row( StringBuilder rows, string key, string english, string chinese, string pseudo )
    {
        Assert.Equal( PseudoLocale.Expand( english ), pseudo );
        rows.Append( key ).Append( '\t' ).Append( english ).Append( '\t' ).Append( chinese ).Append( '\n' );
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
