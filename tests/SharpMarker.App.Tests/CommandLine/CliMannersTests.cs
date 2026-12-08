using System.Runtime.Versioning;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed partial class CliMannersTests : IDisposable
{
    private readonly CommandLineTests _cli = new( );

    public void Dispose( ) => _cli.Dispose( );

    [Theory]
    [InlineData( "--toogle", "--toggle" )]
    [InlineData( "--print-keymp", "--print-keymap" )]
    [InlineData( "--daemon-action=freez", "toggle_freeze" )]
    public async Task ASpellingMistakeSuggestsAnAcceptedName( string argument, string suggestion )
    {
        var result = await _cli.Run( argument );

        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "Did you mean", result.Error );
        Assert.Contains( suggestion, result.Error );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    [Fact]
    public async Task AnUnrelatedOptionOffersHelpWithoutGuessing( )
    {
        var result = await _cli.Run( "--zxqvbn" );

        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "wayscriber --help", result.Error );
        Assert.DoesNotContain( "Did you mean", result.Error );
    }

    [Fact]
    public async Task StandardHelpGroupsActionsAndEndsWithTwoNextSteps( )
    {
        var result = await _cli.Run( "--help" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "Exit codes", result.Output.Split( '\n' )[2] );
        Assert.Contains( "\nRun\n", result.Output );
        Assert.Contains( "\nDraw\n", result.Output );
        Assert.Contains( "\nSessions\n", result.Output );
        Assert.Contains( "\nSetup\n", result.Output );
        Assert.Contains( "\nDiagnostics\n", result.Output );
        Assert.Contains( "--print-keymap [--json]", result.Output );
        Assert.Contains( "\nExamples\n", result.Output );
        Assert.EndsWith( "Run wayscriber --list-commands for every command. Run wayscriber --doctor if something does not work.", result.Output.TrimEnd( ) );
    }

    [Fact]
    public async Task HelpAndSpellingHintsUseTheRequestedLanguage( )
    {
        var help = await _cli.Run( "--help", "--language=zh-CN" );
        var typo = await _cli.Run( "--toogle", "--language=zh-CN" );

        Assert.Contains( "退出代码", help.Output );
        Assert.Contains( "--print-keymap [--json]", help.Output );
        Assert.Contains( "您是否要用", typo.Error );
        Assert.Contains( "--toggle", typo.Error );
    }

    [Fact]
    public async Task RenamingAnUnknownSessionReturnsTargetNotFound( )
    {
        var result = await _cli.Run( "--rename-session", "Talk", "--session", Path.Combine( _cli.Profile( "HOME" ), "absent.wayscriber" ) );

        Assert.Equal( 3, result.ExitCode );
        Assert.Contains( "recent-session catalogue", result.Error );
        Assert.Contains( "Settings", result.Error );
    }
}
