using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace SharpMarker.App.Tests;

public sealed class LaunchOptionsTests
{
    private const string Home = "/home/marker";

    [Theory]
    [InlineData( "--toggle" )]
    [InlineData( "--stop" )]
    [InlineData( "--signal" )]
    public void ControlClientsDoNotRequireAnOverlayLaunch( string flag )
    {
        var options = LaunchOptions.Parse( [flag] );
        Assert.False( options.Active );
        Assert.False( options.Daemon );
        Assert.NotNull( options.Control );
    }

    [Theory]
    [InlineData( "--active" )]
    [InlineData( "--daemon" )]
    [InlineData( "--stop" )]
    [InlineData( "--signal" )]
    [InlineData( "--print-config" )]
    public void ToggleCannotBeCombinedWithAnotherLaunchOrControl( string flag ) =>
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--toggle", flag] ) );

    [Theory]
    [InlineData( "--unknown" )]
    [InlineData( "--session" )]
    public void RejectsUnsupportedOrMissingArguments( string argument ) =>
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", argument] ) );

    [Fact]
    public void ParsesExplicitActiveOptionsWithoutStartingAnyService( )
    {
        var options = LaunchOptions.Parse( ["--active", "--mode", "whiteboard", "--session", "test.json", "--verbose"] );
        Assert.Equal( "whiteboard", options.Mode );
        Assert.Equal( Path.GetFullPath( "test.json" ), options.Session );
        Assert.True( options.Verbose );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", "--active"] ) );
    }

    [Fact]
    public void LegacyShortAliasesSelectTheSameOptionsAsTheLongForms( )
    {
        var options = LaunchOptions.Parse( ["-a", "-d", "-v", "-m", "black", "-c", "chosen.json"], Home );

        Assert.Equal( LaunchOptions.Parse( ["--active", "--daemon", "--verbose", "--mode", "black", "--config", "chosen.json"], Home ), options );
        Assert.True( options.Active );
        Assert.True( options.Daemon );
        Assert.True( options.Verbose );
        Assert.Equal( "blackboard", options.Mode );
        Assert.Equal( Path.GetFullPath( "chosen.json" ), options.Config );
        Assert.True( LaunchOptions.Parse( ["-h"] )
            .Help );
    }

    [Theory]
    [InlineData( "--mode=white", "--mode", "white" )]
    [InlineData( "--session=named.wayscriber", "--session", "named.wayscriber" )]
    [InlineData( "--config=chosen.json", "--config", "chosen.json" )]
    [InlineData( "--log-file=overlay.log", "--log-file", "overlay.log" )]
    public void EveryValueOptionAcceptsAnAttachedValue( string attached, string option, string value )
    {
        var parsed = LaunchOptions.Parse( ["--active", attached], Home );

        Assert.NotEqual( LaunchOptions.Parse( ["--active"], Home ), parsed );
        Assert.Equal( LaunchOptions.Parse( ["--active", option, value], Home ), parsed );
    }

    [Theory]
    [InlineData( "transparent", "overlay" )]
    [InlineData( "default", "overlay" )]
    [InlineData( "overlay", "overlay" )]
    [InlineData( "whiteboard", "whiteboard" )]
    [InlineData( "white", "whiteboard" )]
    [InlineData( "white-board", "whiteboard" )]
    [InlineData( "blackboard", "blackboard" )]
    [InlineData( "black", "blackboard" )]
    [InlineData( "black-board", "blackboard" )]
    [InlineData( " White-Board ", "whiteboard" )]
    [InlineData( "BLACK", "blackboard" )]
    [InlineData( "kanban", "kanban" )]
    [InlineData( " Board-2 ", "board-2" )]
    public void ABoardIdOrALegacyModeWordIsAcceptedInEveryForm( string value, string mode )
    {
        Assert.Equal( mode, LaunchOptions.Parse( ["--active", "--mode", value] )
            .Mode );

        Assert.Equal( mode, LaunchOptions.Parse( ["--active", "--mode=" + value] )
            .Mode );

        Assert.Equal( mode, LaunchOptions.Parse( ["-a", "-m", value] )
            .Mode );
    }

    [Theory]
    [InlineData( "white board" )]
    [InlineData( "bad_id" )]
    [InlineData( "-board" )]
    public void AMalformedBoardIdIsRefusedWithAnExample( string value )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", "--mode=" + value] ) );

        Assert.Equal( "--mode requires a board id, such as overlay, whiteboard or blackboard.", error.Message );
    }

    [Theory]
    [InlineData( "--session", "~/named.wayscriber", "/home/marker/named.wayscriber" )]
    [InlineData( "--config", "~/settings/config.json", "/home/marker/settings/config.json" )]
    [InlineData( "--log-file", "~/overlay.log", "/home/marker/overlay.log" )]
    [InlineData( "-c", "~/config.json", "/home/marker/config.json" )]
    [InlineData( "--log-file", "~", "/home/marker" )]
    public void PathOptionsExpandALeadingTildeToHome( string option, string value, string expected )
    {
        var separated = LaunchOptions.Parse( ["--active", option, value], Home );
        var attached = option.StartsWith( "--", StringComparison.Ordinal ) ? LaunchOptions.Parse( ["--active", option + "=" + value], Home ) : separated;

        Assert.Equal( expected, separated.Session ?? separated.Config ?? separated.LogFile );
        Assert.Equal( separated, attached );
    }

    [Fact]
    public void OnlyTheCurrentUsersTildePrefixIsExpanded( )
    {
        Assert.Equal( Path.GetFullPath( "~other/config.json" ), LaunchOptions.Parse( ["--active", "--config", "~other/config.json"], Home )
            .Config );

        Assert.Equal( Path.GetFullPath( "a/~/b" ), LaunchOptions.Parse( ["--active", "--config", "a/~/b"], Home )
            .Config );

        Assert.Contains( "HOME", Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", "--config", "~/c.json"], "" ) )
            .Message );
    }

    /// <summary>A path the shell left quoted expands its environment variables as a configured path does.</summary>
    [Fact]
    public void PathOptionsExpandEnvironmentVariablesAsConfiguredPathsDo( )
    {
        Environment.SetEnvironmentVariable( "WAYSCRIBER_LAUNCH_OPTIONS_TEST_ROOT", "/srv/launch" );
        var options = LaunchOptions.Parse( ["--active", "--config", "${WAYSCRIBER_LAUNCH_OPTIONS_TEST_ROOT}/config.json"], Home );

        Assert.Equal( "/srv/launch/config.json", options.Config );
    }

    /// <summary>
    /// A path option is resolved once, where it is read, and the store, the session and the log take it as it is. With ROOT=/x/$LEAF and
    /// LEAF=wrong, --config '$ROOT/config.json' once loaded /x/wrong/config.json, as the store expanded the resolved path again.
    /// </summary>
    [Fact]
    public void APathOptionIsExpandedOnlyOnce( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-launch-once-" );
        try
        {
            Environment.SetEnvironmentVariable( "WAYSCRIBER_LAUNCH_ONCE_LEAF", "wrong" );
            Environment.SetEnvironmentVariable( "WAYSCRIBER_LAUNCH_ONCE_ROOT", Path.Combine( root.FullName, "$WAYSCRIBER_LAUNCH_ONCE_LEAF" ) );
            var literal = Directory.CreateDirectory( Path.Combine( root.FullName, "$WAYSCRIBER_LAUNCH_ONCE_LEAF" ) ).FullName;
            string[] arguments =
            [
                "--active", "--config", "$WAYSCRIBER_LAUNCH_ONCE_ROOT/config.json", "--session", "${WAYSCRIBER_LAUNCH_ONCE_ROOT}/drawing.wayscriber",
                "--log-file", "$WAYSCRIBER_LAUNCH_ONCE_ROOT/overlay.log"
            ];

            var options = LaunchOptions.Parse( arguments, Home );
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );

            Assert.Equal( Path.Combine( literal, "config.json" ), new ConfigurationStore( paths, options.Config ).WritePath );
            Assert.Equal( Path.Combine( literal, "drawing.wayscriber" ), SessionCli.SessionTarget( options.Session, new( ), paths ) );
            var logs = new SharpMarker.App.Logging.FileLoggerProvider( options.LogFile!, LogLevel.Information, TimeProvider.System );
            logs.Dispose( );

            Assert.True( File.Exists( Path.Combine( literal, "overlay.log" ) ) );
            Assert.False( Directory.Exists( Path.Combine( root.FullName, "wrong" ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void DoubleDashEndsTheOptionsAndNothingMayFollowIt( )
    {
        Assert.True( LaunchOptions.Parse( ["--active", "--"] )
            .Active );

        var operand = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", "--", "drawing.wayscriber"] ) );
        Assert.Contains( "'drawing.wayscriber' after --", operand.Message );

        // An option after -- is an operand, not an option.
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", "--", "--verbose"] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--", "--active"] ) );
    }

    [Theory]
    [InlineData( "-a", "--active" )]
    [InlineData( "-m", "white", "--mode=black" )]
    [InlineData( "--config=one.json", "-c", "two.json" )]
    [InlineData( "-v", "--verbose" )]
    public void AnAliasAndItsLongFormAreTheSameOptionTwice( params string[] arguments )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--daemon", .. arguments] ) );

        Assert.StartsWith( "Duplicate argument '--", error.Message );
    }

    [Theory]
    [InlineData( "--active=yes", "--active does not take a value." )]
    [InlineData( "--print-config=true", "--print-config does not take a value." )]
    [InlineData( "--config=", "--config requires a value." )]
    [InlineData( "-m=white", "Unknown argument '-m=white'." )]
    [InlineData( "-x", "Unknown argument '-x'." )]
    [InlineData( "--colour=red", "Unknown argument '--colour=red'." )]
    public void MalformedOptionsAreRefusedWithTheirName( string argument, string message ) =>
        Assert.Equal( message, Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--daemon", argument] ) )
            .Message );

    [Fact]
    public void ASeparatedValueCannotSwallowTheNextOptionButAnAttachedOneMay( )
    {
        Assert.Equal( "--config requires a value.", Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--config", "-a"] ) )
            .Message );

        Assert.Equal( "--session requires a value.", Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", "--session", "--verbose"] ) )
            .Message );

        Assert.Equal( Path.GetFullPath( "-odd.json" ), LaunchOptions.Parse( ["--active", "--config=-odd.json"] )
            .Config );
    }

    /// <summary><c>--frozen</c> makes the toggle one that opens the overlay frozen; with anything else it means nothing and is refused.</summary>
    [Fact]
    public void FrozenTurnsTheToggleIntoOneThatOpensFrozen( )
    {
        Assert.Equal( DaemonControl.ToggleFrozen, LaunchOptions.Parse( ["--toggle", "--frozen"] )
            .Control );

        Assert.Equal( DaemonControl.ToggleFrozen, LaunchOptions.Parse( ["--frozen", "--toggle"] )
            .Control );

        string[][] refused = [["--frozen"], ["--stop", "--frozen"], ["--active", "--frozen"], ["--daemon", "--frozen"]];
        foreach ( var arguments in refused )
        {
            Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( arguments ) );
        }
    }

    /// <summary><c>--passthrough</c> is a control request of its own: it cannot open frozen or join another request or overlay options.</summary>
    [Fact]
    public void PassthroughIsAControlRequestOfItsOwn( )
    {
        Assert.Equal( DaemonControl.TogglePassthrough, LaunchOptions.Parse( ["--passthrough"] )
            .Control );

        string[][] refused = [["--passthrough", "--toggle"], ["--passthrough", "--frozen"], ["--passthrough", "--active"], ["--passthrough", "-c", "c.json"]];
        foreach ( var arguments in refused )
        {
            Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( arguments ) );
        }
    }

    [Theory]
    [InlineData( "--draw-on", DaemonControl.DrawOn )]
    [InlineData( "--draw-off", DaemonControl.DrawOff )]
    [InlineData( "--draw-toggle", DaemonControl.DrawToggle )]
    [InlineData( "--draw-stroke", DaemonControl.DrawStroke )]
    public void DrawingFlagsAreControlRequestsOfTheirOwn( string flag, DaemonControl control )
    {
        Assert.Equal( control, LaunchOptions.Parse( [flag] )
            .Control );

        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( [flag, "--passthrough"] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( [flag, "--active"] ) );
    }

    [Fact]
    public void SignalIsTheDaemonsActivationToggleOverTheControlSocket( )
    {
        Assert.Equal( DaemonControl.Toggle, LaunchOptions.Parse( ["--signal"] )
            .Control );

        Assert.Equal( DaemonControl.Stop, LaunchOptions.Parse( ["--stop"] )
            .Control );

        Assert.Equal( "Use only one control request.", Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--signal", "--stop"] ) )
            .Message );

        Assert.Equal( "Control requests cannot be combined with overlay options.", Assert
            .Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--signal", "-c", "config.json"] ) )
            .Message );
    }

    [Fact]
    public void PrintConfigAcceptsTheConfigSelectionInEveryForm( )
    {
        var options = LaunchOptions.Parse( ["--print-config", "--config=~/chosen.json"], Home );

        Assert.True( options.PrintConfig );
        Assert.Equal( "/home/marker/chosen.json", options.Config );
        Assert.Equal( options, LaunchOptions.Parse( ["-c", "~/chosen.json", "--print-config"], Home ) );
        Assert.Null( LaunchOptions.Parse( ["--print-config"] )
            .Config );
    }

    [Theory]
    [InlineData( "-a" )]
    [InlineData( "--daemon" )]
    [InlineData( "-v" )]
    [InlineData( "--mode", "white" )]
    [InlineData( "--session", "named.wayscriber" )]
    [InlineData( "--log-file", "overlay.log" )]
    public void PrintConfigCannotBeCombinedWithLaunchOptions( params string[] extra )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--print-config", .. extra] ) );

        Assert.Equal( "--print-config can be combined only with --config.", error.Message );
    }

    [Fact]
    public void InformationalFlagsDoNotNeedAnActionButStillValidateTheRest( )
    {
        Assert.True( LaunchOptions.Parse( ["--help", "--verbose"] )
            .Help );

        Assert.True( LaunchOptions.Parse( ["--version", "--print-config"] )
            .Version );

        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["-h", "--toggle", "--active"] ) );
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["-v"] ) );
        Assert.Equal( "Use --active, --daemon, --toggle, --stop, --signal, --daemon-action NAME, --list-commands, --print-config or --about.", error.Message );
    }

    [Fact]
    public void AboutIsAStandaloneRequest( )
    {
        var options = LaunchOptions.Parse( ["--about"] );

        Assert.True( options.About );
        Assert.False( options.Active );
        Assert.False( options.Daemon );
        Assert.Null( options.Control );
        Assert.False( options.PrintConfig );
        Assert.Null( options.Config );
    }

    [Theory]
    [InlineData( "--active" )]
    [InlineData( "-d" )]
    [InlineData( "--mode", "white" )]
    [InlineData( "--session", "named.wayscriber" )]
    [InlineData( "--log-file", "overlay.log" )]
    [InlineData( "-v" )]
    [InlineData( "--toggle" )]
    [InlineData( "--stop" )]
    [InlineData( "--signal" )]
    [InlineData( "--config", "chosen.json" )]
    [InlineData( "--print-config" )]
    public void AboutCannotBeCombinedWithLaunchControlOrConfigurationOptions( params string[] extra )
    {
        foreach ( var arguments in new[]
                 {
                     ["--about", .. extra], extra
                         .Append( "--about" )
                         .ToArray( )
                 } )
        {
            var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( arguments ) );

            Assert.Contains( "--about", error.Message );
        }
    }

    [Fact]
    public void HelpAndVersionStillValidateAndWinOverAbout( )
    {
        Assert.True( LaunchOptions.Parse( ["--about", "--version"] )
            .Version );

        Assert.True( LaunchOptions.Parse( ["-h", "--about"] )
            .Help );

        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--version", "--about", "--active"] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--about", "--about"] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--about=yes"] ) );
    }
}
