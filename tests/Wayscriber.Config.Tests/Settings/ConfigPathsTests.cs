using Wayscriber.Config;

namespace Wayscriber.Config.Tests;

/// <summary>
/// The one path expander that sessions, the screenshot directory, the log file, the command line and the Settings folder dialog share:
/// environment variables, then a leading <c>~</c>, then the working directory.
/// </summary>
public sealed class ConfigPathsTests
{
    /// <summary>A variable only this class sets, so no other test sees it change.</summary>
    private const string Variable = "WAYSCRIBER_CONFIG_PATHS_TEST_ROOT";

    private const string Home = "/home/user";

    static ConfigPathsTests( ) => Environment.SetEnvironmentVariable( Variable, "/srv/marker" );

    [Theory]
    [InlineData( "~/Pictures", "/home/user/Pictures" )]
    [InlineData( "~", "/home/user" )]
    [InlineData( " ~/Pictures ", "/home/user/Pictures" )]
    [InlineData( "~//etc", "/home/user/etc" )]
    [InlineData( "/srv/shots", "/srv/shots" )]
    [InlineData( "$" + Variable + "/shots", "/srv/marker/shots" )]
    [InlineData( "${" + Variable + "}/shots", "/srv/marker/shots" )]
    [InlineData( "%" + Variable + "%/shots", "/srv/marker/shots" )]
    [InlineData( "$" + Variable, "/srv/marker" )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void VariablesAndALeadingTildeExpand( string path, string expected ) =>
        Assert.Equal( Path.GetFullPath( expected ), ConfigPaths.Expand( path, Home ) );

    [Theory]
    [InlineData( "~other/x" )]
    [InlineData( "a/~/b" )]
    [InlineData( "$WAYSCRIBER_UNSET_PATH_VARIABLE/x" )]
    [InlineData( "${WAYSCRIBER_UNSET_PATH_VARIABLE}/x" )]
    [InlineData( "$1/x" )]
    public void AnotherUsersTildeAndUnsetVariablesStayAsWritten( string path ) =>
        Assert.Equal( Path.GetFullPath( path ), ConfigPaths.Expand( path, Home ) );

    /// <summary>A variable's value is not expanded again, as one pass reads every form.</summary>
    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void AVariablesValueIsNotExpandedAgain( )
    {
        const string nested = "WAYSCRIBER_CONFIG_PATHS_TEST_NESTED";
        Environment.SetEnvironmentVariable( nested, "/srv/$" + Variable );

        Assert.Equal( Path.GetFullPath( "/srv/$" + Variable ), ConfigPaths.Expand( "$" + nested, Home ) );
    }

    [Fact]
    public void ACommandLineTildeWithoutAHomeDirectoryIsRefused( )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => ConfigPaths.Expand( "~/c.json", "", requireHome: true ) );

        Assert.Contains( "HOME", error.Message, StringComparison.Ordinal );
        Assert.Equal( Path.GetFullPath( "c.json" ), ConfigPaths.Expand( "~/c.json", "" ) );
    }
}
