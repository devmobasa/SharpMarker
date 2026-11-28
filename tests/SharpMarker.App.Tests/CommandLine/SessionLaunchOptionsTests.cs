using SharpMarker.App;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

public sealed class SessionLaunchOptionsTests
{
    [Theory]
    [InlineData( "--session-info" )]
    [InlineData( "--clear-session" )]
    [InlineData( "--clear-tool-state" )]
    public void OfflineCommandsAcceptOnlyTargetAndConfigSelection( string command )
    {
        Assert.NotNull( LaunchOptions.Parse( [command, "--session-file=named.wayscriber", "--config=chosen.json"] )
            .SessionAction );

        string[][] conflicts =
        [
            ["--active"], ["--daemon"], ["--toggle"], ["--frozen"], ["--freeze"], ["--about"],
            ["--print-config"], ["--mode=white"], ["--verbose"], ["--log-file=test.log"], ["--resume-session"], ["--no-resume-session"],
            ["--exit-after-capture"], ["--no-exit-after-capture"], [command]
        ];

        foreach ( var conflict in conflicts )
        {
            Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( [command, .. conflict] ) );
        }
    }

    [Theory]
    [InlineData( "--clear-session", "--session-info" )]
    [InlineData( "--clear-tool-state", "--clear-session" )]
    [InlineData( "--session-info", "--clear-tool-state" )]
    [InlineData( "--resume-session", "--no-resume-session" )]
    [InlineData( "--exit-after-capture", "--no-exit-after-capture" )]
    public void ConflictingPairsAreRejectedInEitherOrder( string first, string second )
    {
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", first, second] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", second, first] ) );
    }

    [Fact]
    public void SessionFileIsAnAliasIncludingDuplicateDetectionAndTildeExpansion( )
    {
        var named = LaunchOptions.Parse( ["--active", "--session-file", "~/named.wayscriber"], "/profile" );
        Assert.Equal( "/profile/named.wayscriber", named.Session );
        Assert.True( named.ResumeSession );
        Assert.Null( LaunchOptions.Parse( ["--active", "--session=~/named.wayscriber"], "/profile" )
            .ResumeSession );

        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", "--session=a", "--session-file=b"] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", "--session-file="] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", "--session-file", "--verbose"] ) );
    }

    [Theory]
    [InlineData( "--resume-session", true )]
    [InlineData( "--no-resume-session", false )]
    public void ResumeOverridesAreRuntimeOnlyAndKeepOtherConfigurationChanges( string flag, bool resume )
    {
        var launch = LaunchOptions.Parse( ["--active", flag] );
        var authored = new AppConfig { Session = new( ) { Save = !resume, RestoreOnStart = !resume } };
        var runtime = launch.ForRuntime( authored );
        Assert.Equal( resume, runtime.Session.Save );
        Assert.Equal( resume, runtime.Session.RestoreOnStart );
        var edited = runtime with { Drawing = runtime.Drawing with { FontSize = 37 } };
        var persisted = launch.ForPersistence( edited, authored );
        Assert.Equal( !resume, persisted.Session.Save );
        Assert.Equal( !resume, persisted.Session.RestoreOnStart );
        Assert.Equal( 37, persisted.Drawing.FontSize );
        Assert.Equal( resume, launch.ForRuntime( persisted )
            .Session.Save );
    }

    [Theory]
    [InlineData( "--resume-session" )]
    [InlineData( "--no-resume-session" )]
    [InlineData( "--exit-after-capture" )]
    [InlineData( "--no-exit-after-capture" )]
    public void RuntimeOverridesRequireAnOverlayLaunchAndNeverJoinControlRequests( string flag )
    {
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( [flag] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--toggle", flag] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--print-config", flag] ) );
        Assert.True( LaunchOptions.Parse( ["--daemon", flag] )
            .HasRuntimeOverrides );

        Assert.True( LaunchOptions.Parse( ["--freeze", flag] )
            .HasRuntimeOverrides );
    }

    [Fact]
    public void NoResumeCannotDiscardAnExplicitSessionAndRenameRequiresATargetAndValidName( )
    {
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--active", "--no-resume-session", "--session-file=chosen.wayscriber"] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--rename-session=Meeting"] ) );
        foreach ( var name in new[] { "", "  ", "bad\nname", new string( 'n', 65 ) } )
        {
            Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--rename-session=" + name, "--session=chosen.wayscriber"] ) );
        }
    }

    [Fact]
    public void FrozenLaunchAndFrozenDaemonActivationsUseDistinctOptions( )
    {
        Assert.True( LaunchOptions.Parse( ["--freeze"] )
            .Freeze );

        Assert.True( LaunchOptions.Parse( ["--daemon", "--freeze-on-show"] )
            .FreezeOnShow );

        string[][] conflicts =
        [
            ["--freeze", "--daemon"], ["--freeze-on-show"], ["--active", "--freeze-on-show"],
            ["--daemon", "--active", "--freeze-on-show"], ["--toggle", "--freeze"], ["--freeze", "--session-info"]
        ];

        foreach ( var arguments in conflicts )
        {
            Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( arguments ) );
        }
    }
}
