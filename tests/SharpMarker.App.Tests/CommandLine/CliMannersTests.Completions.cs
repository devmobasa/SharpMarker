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

    [Fact]
    public async Task BashCompletionsDistinguishChoiceFileAndFreeTextOptions( )
    {
        var result = await _cli.Run( "--completions", "bash" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "--mode|-m) choices='overlay whiteboard blackboard' ;;", result.Output );
        Assert.Contains( "--print-binds) choices='hyprland-lua hyprland-conf' ;;", result.Output );
        Assert.Contains( "--config|--log-file|--session|--session-file|-c)", result.Output );
        Assert.Contains( "compopt -o filenames", result.Output );
        Assert.Contains( "compgen -f -- \"$word\"", result.Output );
        Assert.Contains( "--ask|--lines|--rename-session|--timeout|-n) return ;;", result.Output );
    }

    [Fact]
    public async Task ZshCompletionsDistinguishChoiceFileAndFreeTextOptions( )
    {
        var result = await _cli.Run( "--completions", "zsh" );

        Assert.Equal( 0, result.ExitCode );
        Assert.DoesNotContain( "=-:value:", result.Output );
        Assert.Contains( "'--do=:value:(", result.Output );
        Assert.Contains( "'--mode=:value:(overlay whiteboard blackboard)'", result.Output );
        Assert.Contains( "'-m:value:(overlay whiteboard blackboard)'", result.Output );
        Assert.Contains( "'--print-binds=:value:(hyprland-lua hyprland-conf)'", result.Output );
        Assert.Contains( "'--config=:file:_files'", result.Output );
        Assert.Contains( "'-c:file:_files'", result.Output );
        Assert.Contains( "'--lines=:value:'", result.Output );
        Assert.Contains( "'-n:value:'", result.Output );
        Assert.Contains( "'--rename-session=:value:'", result.Output );
    }

    [Fact]
    public async Task FishCompletionsDistinguishChoiceFileAndFreeTextOptions( )
    {
        var result = await _cli.Run( "--completions", "fish" );
        var lines = result.Output.ReplaceLineEndings( "\n" ).Split( '\n' );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "complete --command wayscriber --long-option mode --require-parameter --no-files --arguments 'overlay whiteboard blackboard'", lines );
        Assert.Contains( "complete --command wayscriber --short-option m --require-parameter --no-files --arguments 'overlay whiteboard blackboard'", lines );
        Assert.Contains(
            "complete --command wayscriber --long-option print-binds --require-parameter --no-files --arguments 'hyprland-lua hyprland-conf'",
            lines );
        Assert.Contains( "complete --command wayscriber --long-option config --require-parameter", lines );
        Assert.Contains( "complete --command wayscriber --short-option c --require-parameter", lines );
        Assert.Contains( "complete --command wayscriber --long-option lines --require-parameter --no-files", lines );
        Assert.Contains( "complete --command wayscriber --short-option n --require-parameter --no-files", lines );
        Assert.Contains( "complete --command wayscriber --long-option rename-session --require-parameter --no-files", lines );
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
