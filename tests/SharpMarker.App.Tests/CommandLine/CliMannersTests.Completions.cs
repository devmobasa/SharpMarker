using System.Runtime.CompilerServices;

namespace SharpMarker.App.Tests;

public sealed partial class CliMannersTests
{
    [Theory]
    [InlineData( "bash" )]
    [InlineData( "zsh" )]
    [InlineData( "fish" )]
    public async Task CompletionScriptsKnowCurrentOptionsLegacyNamesAndCatalogueValues( string shell )
    {
        var result = await _cli.Run( "--completions", shell );

        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Error );
        Assert.Contains( "daemon-action", result.Output );
        Assert.Contains( "toggle_freeze", result.Output );
        Assert.Contains( "capture_full", result.Output );
        Assert.Contains( " input.set-drawing-color ", result.Output );
        Assert.Contains( " set_drawing_color ", result.Output );
        Assert.Contains( "language", result.Output );
        Assert.Contains( "zh-CN", result.Output );
        Assert.Contains( "daemon-toggle", result.Output );
        Assert.Contains( "check-config", result.Output );
        Assert.Contains( "print-keymap", result.Output );
        Assert.Equal( File.ReadAllText( PackagedScript( shell ) ).ReplaceLineEndings( "\n" ), result.Output.ReplaceLineEndings( "\n" ) );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    private static string PackagedScript( string shell, [CallerFilePath] string source = "" ) =>
        Path.Combine( Path.GetDirectoryName( source )!, "../../../packaging/completions", shell );

    [Fact]
    public async Task UnknownCompletionShellIsAUsageError( )
    {
        var result = await _cli.Run( "--completions", "other" );

        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "bash, zsh or fish", result.Error );
        Assert.Empty( result.Output );
    }
}
