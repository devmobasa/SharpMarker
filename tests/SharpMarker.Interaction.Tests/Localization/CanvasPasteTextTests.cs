using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class CanvasPasteTextTests
{
    [Fact]
    public void EveryPasteCaptionHasEnglishChineseAndExactlyOnePseudoTransform( )
    {
        var rows = new StringBuilder( );
        foreach ( var key in Enum.GetValues<CanvasPasteTextKey>( ) )
        {
            var english = UiText.English.CommandPanel.Paste[key];
            Row( rows, key.ToString( ), english, UiText.SimplifiedChinese.CommandPanel.Paste[key], PseudoLocale.Text.CommandPanel.Paste[key] );
        }

        var id = new CommandId( "edit.paste-as-notes" );
        var command = UiText.English.Commands.Entries[id];
        var chinese = UiText.SimplifiedChinese.Commands.Entries[id];
        var pseudo = PseudoLocale.Text.Commands.Entries[id];
        Row( rows, "CommandLabel", command.Label, chinese.Label, pseudo.Label );
        Row( rows, "CommandCategory", command.Category, chinese.Category, pseudo.Category );
        Row( rows, "CommandKeywords", command.Keywords, chinese.Keywords, pseudo.Keywords );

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
        var path = Path.ChangeExtension( source, ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( Path.ChangeExtension( source, ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
