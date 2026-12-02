#pragma warning disable CA1416
using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed class ConfigurationWatcherSubscriptionsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-review-" ).FullName;

    private readonly ITestOutputHelper _out;

    public ConfigurationWatcherSubscriptionsTests( ITestOutputHelper output ) => _out = output;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task WatcherSubscriptionsStayBoundedWithThousandsOfUnrelatedFolders( )
    {
        var configuration = typeof( ConfigurationWatcherSubscriptionsTests )
            .Assembly.GetCustomAttributes( typeof( System.Reflection.AssemblyConfigurationAttribute ), false )
            .Cast<System.Reflection.AssemblyConfigurationAttribute>( )
            .Single( ).Configuration;

        var repository = new DirectoryInfo( AppContext.BaseDirectory );
        while ( repository is not null && !File.Exists( Path.Combine( repository.FullName, "SharpMarker.slnx" ) ) )
        {
            repository = repository.Parent;
        }

        Assert.NotNull( repository );
        var fixture = Path.Combine( repository.FullName, "tools", "SharpMarker.WatcherProbe", "bin", configuration, "net11.0",
            "SharpMarker.WatcherProbe.dll" );

        var info = new ProcessStartInfo( "dotnet" ) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        info.ArgumentList.Add( fixture );
        info.ArgumentList.Add( _root );
        info.ArgumentList.Add( "--subscriptions" );
        using var worker = Process.Start( info )!;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( 20 ) );
        try
        {
            var output = await worker.StandardOutput.ReadToEndAsync( deadline.Token );
            var error = await worker.StandardError.ReadToEndAsync( deadline.Token );
            await worker.WaitForExitAsync( deadline.Token );
            Assert.True( worker.ExitCode == 0, output + error );
            using var receipt = System.Text.Json.JsonDocument.Parse( output );
            Assert.Equal( 2000, receipt
                .RootElement.GetProperty( "UnrelatedFolders" )
                .GetInt32( ) );

            Assert.InRange( receipt
                .RootElement.GetProperty( "Watches" )
                .GetInt32( ), 1, 20 );

            Assert.Equal( 0, receipt
                .RootElement.GetProperty( "RetainedAfterDispose" )
                .GetInt32( ) );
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

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task WatcherResubscribesAfterDirectoryRecreation( )
    {
        var dir = Path.GetDirectoryName( Paths.Config )!;
        Directory.CreateDirectory( dir );
        File.WriteAllText( Paths.Config, "{\"drawing\":{\"fontSize\":24}}" );
        var store = new ConfigurationStore( Paths );
        await using var watcher = new ConfigurationWatcher( store );
        Directory.Delete( dir, recursive: true );
        await Task.Delay( 500, TestContext.Current.CancellationToken );
        Directory.CreateDirectory( dir );
        File.WriteAllText( Paths.Config, "{\"drawing\":{\"fontSize\":30}}" );
        var seen = new List<float>( );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( 3 ) );
        try
        {
            while ( true )
            {
                var reload = await watcher.Reloads.ReadAsync( deadline.Token );
                seen.Add( reload.Config.Drawing.FontSize );
                if ( reload.Config.Drawing.FontSize == 30 )
                {
                    break;
                }
            }
        }
        catch ( OperationCanceledException )
        {
        }

        _out.WriteLine( "reloads: " + string.Join( ",", seen ) );
        Assert.Contains( 30f, seen );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task SelfWriteProducesReload( )
    {
        var store = new ConfigurationStore( Paths );
        Assert.True( store.Save( new( ) )
            .Success );

        await using var watcher = new ConfigurationWatcher( store );
        Assert.True( store.Save( new( ) { Drawing = new( ) { FontSize = 30 } } )
            .Success );

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( 3 ) );

        // Under load the watcher may still observe the initial file before the self-write; only the self-write must arrive.
        var reload = await watcher.Reloads.ReadAsync( deadline.Token );
        while ( reload.Config.Drawing.FontSize != 30 )
        {
            reload = await watcher.Reloads.ReadAsync( deadline.Token );
        }

        Assert.Equal( 30, reload.Config.Drawing.FontSize );
        await Task.Delay( 600, TestContext.Current.CancellationToken );
        Assert.False( watcher.Reloads.TryRead( out _ ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
