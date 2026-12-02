using System.Diagnostics;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class ConfigurationWatcherRecoveryTests
{
    [Fact]
    public async Task AWatcherCanCloseWhileNativeFontEnumerationIsHeldPending( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-watch-fonts-" );
        try
        {
            using var worker = Start( Fixture( ), root.FullName, "--pending-fonts" );
            try
            {
                var output = worker.StandardOutput.ReadToEndAsync( TestContext.Current.CancellationToken );
                var error = worker.StandardError.ReadToEndAsync( TestContext.Current.CancellationToken );
                await worker
                    .WaitForExitAsync( TestContext.Current.CancellationToken )
                    .WaitAsync( TimeSpan.FromSeconds( 20 ), TestContext.Current.CancellationToken );

                Assert.True( worker.ExitCode == 0, await output + await error );
                Assert.Contains( "Watcher closed with font enumeration pending", await output, StringComparison.Ordinal );
            }
            finally
            {
                if ( !worker.HasExited )
                {
                    worker.Kill( entireProcessTree: true );
                    await worker.WaitForExitAsync( CancellationToken.None );
                }
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task UnwatchableFoldersBackOffReportOnceAndRecoverWithoutFileChanges( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-watch-closing-" ).FullName;

        try
        {
            Assert.SkipWhen( LinuxFileStatus.OfLink( root )?.UserId == 0, "Root bypasses directory read permissions." );

            // Measure the watcher process, excluding the test runner's reporting, GC and other test work.
            using var worker = Start( Fixture( ), root );
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 40 ) );
            try
            {
                var output = await worker.StandardOutput.ReadToEndAsync( deadline.Token );
                var error = await worker.StandardError.ReadToEndAsync( deadline.Token );
                await worker.WaitForExitAsync( deadline.Token );
                Assert.True( worker.ExitCode == 0, output + error );
                using var result = JsonDocument.Parse( output );
                var measured = result.RootElement;
                Assert.Equal( 1, measured
                    .GetProperty( "Failures" )
                    .GetInt32( ) );

                Assert.InRange( measured
                    .GetProperty( "Reloads" )
                    .GetInt32( ), 1, 2 );

                var cpuMilliseconds = measured
                    .GetProperty( "CpuMilliseconds" )
                    .GetDouble( );

                // A retry loop with no backoff spends most of the four seconds; a quiet watcher needs a few milliseconds alone, and up to about a
                // third of a second while the other test assemblies of a full run load the machine and the worker's startup spills into the window.
                Assert.True( cpuMilliseconds < 1000, $"Unwatchable folder consumed {cpuMilliseconds:F1} ms CPU in four seconds." );
                Assert.Equal( 31, measured
                    .GetProperty( "RecoveredFontSize" )
                    .GetInt32( ) );

                Assert.True( measured
                    .GetProperty( "RecoveredWithoutFileChange" )
                    .GetBoolean( ) );
            }
            finally
            {
                if ( !worker.HasExited )
                {
                    worker.Kill( entireProcessTree: true );
                    await worker.WaitForExitAsync( CancellationToken.None );
                }
            }
        }
        finally
        {
            Directory.Delete( root, recursive: true );
        }
    }

    private static Process Start( params string[] arguments )
    {
        var info = new ProcessStartInfo( "dotnet" ) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };

        // Native AOT has no background JIT; exclude tiering CPU from the idle regression.
        info.Environment["DOTNET_TieredCompilation"] = "0";
        if ( arguments.Contains( "--pending-fonts", StringComparer.Ordinal ) )
        {
            info.Environment["FONTCONFIG_FILE"] = Path.Combine( arguments[1], "fonts.pipe" );
        }

        foreach ( var argument in arguments )
        {
            info.ArgumentList.Add( argument );
        }

        return Process.Start( info )!;
    }

    private static string Fixture( )
    {
        var configuration = typeof( ConfigurationWatcherRecoveryTests )
            .Assembly.GetCustomAttributes( typeof( System.Reflection.AssemblyConfigurationAttribute ), false )
            .Cast<System.Reflection.AssemblyConfigurationAttribute>( )
            .Single( ).Configuration;

        var repository = new DirectoryInfo( AppContext.BaseDirectory );
        while ( repository is not null && !File.Exists( Path.Combine( repository.FullName, "SharpMarker.slnx" ) ) )
        {
            repository = repository.Parent;
        }

        Assert.NotNull( repository );

        return Path.Combine( repository.FullName, "tools", "SharpMarker.WatcherProbe", "bin", configuration, "net11.0",
            "SharpMarker.WatcherProbe.dll" );
    }
}
