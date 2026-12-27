using System.Runtime.Versioning;
using Wayscriber.App;
using Wayscriber.Config;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

/// <summary><c>wayscriber --about</c> against a stand-in companion found by name in a private bundle folder.</summary>
[SupportedOSPlatform( "linux" )]
public sealed class AboutLauncherTests
{
    [Theory]
    [InlineData( UiLanguageNames.English )]
    [InlineData( UiLanguageNames.SimplifiedChinese )]
    public async Task TheBundledWindowReceivesTheInvokingExecutablesBuildOverItsOwnerPipe( string language )
    {
        using var companion = new StandInTool( "printf '%s\\n' \"$@\" > \"$0.args\"\nprintf '{\"event\":\"ready\"}\\n'\nexit 0\n", "wayscriber-configurator" );
        using var error = new StringWriter( );

        var exit = await AboutLauncher.RunAsync( companion.Folder, error, TimeProvider.System, TestContext.Current.CancellationToken,
            language: UiLanguages.Resolve( language, new( ) ).Language );

        Assert.Equal( 0, exit );
        Assert.Empty( error.ToString( ) );
        var build = AppBuild.InformationalVersion;
        Assert.NotNull( build );
        Assert.Equal( ["--owner-pipe", "--about", "--app-build", build, "--ui-language", language], File.ReadAllLines( companion.Path + ".args" ) );
        Assert.Matches( "^[0-9]+\\.[0-9]+\\.[0-9]+\\+[0-9a-f]{40}$", build );
        Assert.NotNull( BuildInfo.Parse( build )
            .Revision );
    }

    [Fact]
    public async Task TextTheWindowStillOwnedIsKeptOnTheClipboardAfterItExits( )
    {
        using var companion =
            new StandInTool(
                "printf '{\"event\":\"ready\"}\\n'\n" + "printf '{\"event\":\"clipboard\",\"text\":\"Wayscriber\\\\nVersion: 0.1.0\"}\\n'\nexit 0\n",
                "wayscriber-configurator" );

        using var writer = new StandInTool( "printf '%s' \"$2\" > \"$0.mime\"\ncat > \"$0.bytes\"\n" );
        using var error = new StringWriter( );

        var exit = await AboutLauncher.RunAsync( companion.Folder, error, TimeProvider.System, TestContext.Current.CancellationToken,
            new Wayscriber.Services.Clipboard.ClipboardService( TimeProvider.System, writer: writer.Path ) );

        Assert.Equal( 0, exit );
        Assert.Empty( error.ToString( ) );
        Assert.Equal( "text/plain;charset=utf-8", File.ReadAllText( writer.Path + ".mime" ) );
        Assert.Equal( "Wayscriber\nVersion: 0.1.0", File.ReadAllText( writer.Path + ".bytes" ) );
    }

    [Fact]
    public async Task AClipboardThatCannotKeepTheTextIsReported( )
    {
        using var companion = new StandInTool( "printf '{\"event\":\"ready\"}\\n'\nprintf '{\"event\":\"clipboard\",\"text\":\"0.1.0\"}\\n'\nexit 0\n",
            "wayscriber-configurator" );

        using var writer = new StandInTool( "cat > /dev/null\nexit 4\n" );
        using var error = new StringWriter( );

        var exit = await AboutLauncher.RunAsync( companion.Folder, error, TimeProvider.System, TestContext.Current.CancellationToken,
            new Wayscriber.Services.Clipboard.ClipboardService( TimeProvider.System, writer: writer.Path ) );

        Assert.Equal( 1, exit );
        Assert.Equal( "About closed, but its copied text could not be kept on the clipboard: exit 4", error
            .ToString( )
            .Trim( ) );
    }

    [Fact]
    public async Task AWindowThatCannotOpenIsReportedWithAFailureExit( )
    {
        using var companion = new StandInTool( "printf '{\"event\":\"failed\",\"reason\":\"no display\"}\\n'\nexit 1\n", "wayscriber-configurator" );
        using var error = new StringWriter( );

        var exit = await AboutLauncher.RunAsync( companion.Folder, error, TimeProvider.System, TestContext.Current.CancellationToken );

        Assert.Equal( 1, exit );
        Assert.Equal( "About window failed: no display", error
            .ToString( )
            .Trim( ) );
    }

    [Fact]
    public async Task AMissingCompanionNamesTheFolderItWasExpectedIn( )
    {
        var empty = Directory.CreateTempSubdirectory( "sm-about-missing-" );
        try
        {
            using var error = new StringWriter( );

            var exit = await AboutLauncher.RunAsync( empty.FullName, error, TimeProvider.System, TestContext.Current.CancellationToken );

            Assert.Equal( 1, exit );
            Assert.Equal( "About is unavailable: the Configurator companion is missing from " + empty.FullName + ".", error
                .ToString( )
                .Trim( ) );
        }
        finally
        {
            empty.Delete( true );
        }
    }
}
