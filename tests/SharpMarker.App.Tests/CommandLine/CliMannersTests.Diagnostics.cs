namespace SharpMarker.App.Tests;

public sealed partial class CliMannersTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task LogsReadsTheNewestLinesFromTheSamePathAsTheLogger( bool custom )
    {
        var path = custom ? Path.Combine( _cli.Profile( "HOME" ), "custom.log" ) : _cli.Paths.Log;
        CommandLineTests.WriteConfig( path, "old\nnewer\nnewest\n" );

        var result = await _cli.Run( custom ? ["--logs", "--lines=2", "--log-file=~/custom.log"] : ["--logs", "-n", "2"] );

        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( "newer\nnewest\n", result.Output );
        Assert.Empty( result.Error );
    }

    [Fact]
    public async Task MissingLogReturnsNotFoundAndSaysHowToWriteOne( )
    {
        var result = await _cli.Run( "--logs" );

        Assert.Equal( 3, result.ExitCode );
        Assert.Contains( _cli.Paths.Log, result.Error );
        Assert.Contains( "wayscriber --active --log-file", result.Error );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    [Theory]
    [InlineData( "--lines=-1" )]
    [InlineData( "--lines=2147483648" )]
    [InlineData( "--lines=no" )]
    [InlineData( "--active" )]
    public async Task LogOptionsCannotSkipValidationOrLaunchTheOverlay( string argument )
    {
        var result = await _cli.Run( "--logs", argument );

        Assert.Equal( 2, result.ExitCode );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    [Fact]
    public async Task ZeroLogLinesOmitsTheHistory( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Log, "old\n" );

        var result = await _cli.Run( "--logs", "--lines", "0" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Output );
    }

    [Fact]
    public async Task CheckingAMissingConfigPrintsItsPathWithoutCreatingAnything( )
    {
        var result = await _cli.Run( "--check-config" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( _cli.Paths.Config, result.Output );
        Assert.Contains( "File exists: no", result.Output );
        Assert.False( Directory.Exists( _cli.Profile( "XDG_CONFIG_HOME" ) ) );
    }

    [Fact]
    public async Task CheckingConfigReportsReaderDefaultsAndActualBindingOutcomes( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, """
            {"drawing":{"brush":1,"fontSize":false},"daemon":{"enabled":"yes"},
             "keybindings":{"toggle_help":["Ctrl+F8"],"toggle_freeze":["Ctrl+F8","Ctrl+banana"]}}
            """ );

        var result = await _cli.Run( "--check-config" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "File exists: yes", result.Output );
        Assert.Contains( "drawing.brush", result.Output );
        Assert.Contains( "drawing.fontSize", result.Output );
        Assert.Contains( "daemon.enabled", result.Output );
        Assert.Contains( "Effective value: true", result.Output );
        Assert.Contains( "keybindings.zoom.toggle-freeze", result.Output );
        Assert.Contains( "Ctrl+banana", result.Output );
        Assert.Contains( "present.toggle-help keeps Ctrl+F8", result.Output );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    [Fact]
    public async Task AnUnreadableCustomConfigNamesTheActualFallback( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, """{"daemon":{"enabled":false}}""" );
        var path = Path.Combine( _cli.Profile( "HOME" ), "custom.json" );
        CommandLineTests.WriteConfig( path, "{ broken" );

        var result = await _cli.Run( "--check-config", "--config", path );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( path, result.Output );
        Assert.Contains( "File exists: yes", result.Output );
        Assert.Contains( _cli.Paths.Config, result.Output );
    }

    [Fact]
    public async Task CheckingConfigShowsTheBuiltInBindingAndClampedValue( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, """{"keybindings":{"toggle_help":false},"boards":{"maxCount":500}}""" );

        var result = await _cli.Run( "--check-config" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "keybindings.toggle_help", result.Output );
        Assert.Contains( "F1", result.Output );
        Assert.Contains( "boards.maxCount", result.Output );
        Assert.Contains( "Effective value: 99", result.Output );
    }

    [Fact]
    public async Task CheckingConfigDoesNotReportTheNextTemplateAsTheFallbackForAnIgnoredOne( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, """
            {"boards":{"templates":[false,{"id":"talk","name":"Talk","spacing":false}]}}
            """ );

        var result = await _cli.Run( "--check-config" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "[boards.templates.0]: value not allowed. Effective value: ignored", result.Output );
        Assert.Contains( "[boards.templates.1.spacing]: value not allowed. Effective value: 40", result.Output );
    }
}
