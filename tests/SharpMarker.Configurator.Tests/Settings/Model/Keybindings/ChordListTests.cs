namespace SharpMarker.Configurator.Tests;

public sealed class ChordListTests
{
    [Theory]
    [InlineData( "Ctrl+K", new[] { "Ctrl+K" } )]
    [InlineData( "ctrl+k, alt+f", new[] { "Ctrl+K", "Alt+F" } )]
    [InlineData( "Ctrl+K\nAlt+F\r\n", new[] { "Ctrl+K", "Alt+F" } )]
    [InlineData( "Ctrl+,", new[] { "Ctrl+," } )]
    [InlineData( ",", new[] { "," } )]
    [InlineData( "A, ,", new[] { "A", "," } )]
    [InlineData( "Ctrl+K, ctrl+k", new[] { "Ctrl+K" } )]
    [InlineData( "  \n ,\n", new[] { "," } )]
    [InlineData( "", new string[0] )]
    public void ChordsAreSplitOnLinesAndCommasAndWrittenInCanonicalForm( string text, string[] expected )
    {
        var result = ChordList.Parse( text );

        Assert.Equal( expected, result.Chords );
        Assert.Empty( result.Errors );
    }

    [Fact]
    public void ChordsTheSyntaxRejectsAreReportedWithTheirReason( )
    {
        var result = ChordList.Parse( "Ctrl+K, Ctrl+Nonsense\nCtrl+A+B" );

        Assert.Equal( ["Ctrl+K"], result.Chords );
        Assert.Equal( 2, result.Errors.Length );
        Assert.StartsWith( "Ctrl+Nonsense: ", ConfiguratorText.English.Keybindings.TextProblem( result.Errors[0].Token,
            ConfiguratorText.English.Keybindings.Problem( result.Errors[0].Problem ) ), StringComparison.Ordinal );
    }
}
