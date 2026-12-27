using System.Collections.Concurrent;
using Wayscriber.App;
using Wayscriber.Services;

namespace Wayscriber.App.Tests;

public sealed partial class CommandLineTests
{
    [Fact]
    public async Task TheLanguageListingPrintsCodesAndEndonymsWithoutAProfile( )
    {
        var result = await Run( "--list-languages" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Error );
        Assert.Equal( ["en\tEnglish", "zh-CN\t简体中文"], result.Output.Split( '\n', StringSplitOptions.RemoveEmptyEntries ) );
        Assert.False( Directory.Exists( _paths.StateDirectory ) );
    }

    [Fact]
    public async Task DaemonToggleReachesTheHolderAsAToggleAndUppercaseVPrintsTheVersion( )
    {
        using var holder = DaemonInstance.TryAcquire( _paths.StateDirectory, daemon: true );
        var requests = new ConcurrentQueue<ControlRequest>( );
        holder!.RegisterRequests( requests.Enqueue );

        var toggle = await Run( "--daemon-toggle" );
        var version = await Run( "-V" );

        Assert.Equal( 0, toggle.ExitCode );
        Assert.Equal( DaemonControl.Toggle, Assert.Single( requests ).Control );
        Assert.Equal( 0, version.ExitCode );
        Assert.Equal( $"Wayscriber {AppBuild.InformationalVersion}", version.Output.Trim( ) );
        Assert.Matches( "^Wayscriber [0-9]+\\.[0-9]+\\.[0-9]+\\+[0-9a-f]{40}$", version.Output.Trim( ) );
    }

    [Fact]
    public async Task TheHelpDescribesTheUpdateCheckItRunsAndTheWayscriberNames( )
    {
        var help = await Run( "--help" );

        Assert.Contains( "--check-update    Look for a newer version without downloading it", help.Output );
        Assert.Contains( "--daemon-toggle   Wayscriber's name for --toggle", help.Output );
        Assert.Contains( "--list-languages  Print the interface language codes and their names, one per line", help.Output );
        Assert.Contains( "-V, --version", help.Output );
        Assert.DoesNotContain( "main branch", help.Output );
    }
}
