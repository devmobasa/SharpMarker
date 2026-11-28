using System.Diagnostics;
using System.Text.Json;
using SharpMarker.Config;
using ConfigTokens = global::SharpMarker.Config;

if ( !OperatingSystem.IsLinux( ) )
{
    throw new PlatformNotSupportedException( "The filesystem watcher probe requires Linux." );
}

var root = args[0];
if ( args.Length > 1 && args[1] == LocalNames.PendingFonts )
{
    await PendingFontsProbe.Run( root );

    return;
}

if ( args.Length > 1 && args[1] == LocalNames.Subscriptions )
{
    await WatcherSubscriptionsProbe.Run( root );

    return;
}

var directory = Directory.CreateDirectory( Path.Combine( root, LocalNames.Unwatchable ) ).FullName;

var path = Path.Combine( directory, ConfigTokens.PathNames.ConfigJson );
File.WriteAllText( path, "{\"drawing\":{\"fontSize\":30}}" );
File.SetUnixFileMode( directory, UnixFileMode.UserWrite | UnixFileMode.UserExecute );
try
{
    var paths = new AppPaths( root, root, root, root );
    await using var watcher = new ConfigurationWatcher( new ConfigurationStore( paths, path ) );
    var results = new List<ConfigLoadResult>( );
    using var startup = new CancellationTokenSource( TimeSpan.FromSeconds( 10 ) );
    do
    {
        results.Add( await watcher.Reloads.ReadAsync( startup.Token ) );
    } while ( !results.Any( result => result.Issues.Any( issue => issue.Key == ConfigTokens.TokenNames.Watcher && issue.Path == directory ) ) );

    await Task.Delay( 400 );
    using var process = Process.GetCurrentProcess( );
    var before = process.TotalProcessorTime;
    using var stop = new CancellationTokenSource( TimeSpan.FromSeconds( 4 ) );
    try
    {
        while ( true )
        {
            results.Add( await watcher.Reloads.ReadAsync( stop.Token ) );
        }
    }
    catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
    {
    }

    process.Refresh( );
    var cpu = (process.TotalProcessorTime - before).TotalMilliseconds;
    var count = results.Count;
    var failures = results
        .SelectMany( result => result.Issues )
        .Count( issue => issue.Key == ConfigTokens.TokenNames.Watcher && issue.Path == directory );

    File.SetUnixFileMode( directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
    using var recoveryOnly = new CancellationTokenSource( TimeSpan.FromSeconds( 12 ) );
    ConfigLoadResult restored;
    do
    {
        restored = await watcher.Reloads.ReadAsync( recoveryOnly.Token );
    } while ( restored.Issues.Any( issue => issue.Key == ConfigTokens.TokenNames.Watcher ) );

    if ( restored.Config.Drawing.FontSize != 30 )
    {
        throw new InvalidOperationException( "Recovery changed the unchanged configuration." );
    }

    File.WriteAllText( path, "{\"drawing\":{\"fontSize\":31}}" );
    using var recovered = new CancellationTokenSource( TimeSpan.FromSeconds( 12 ) );
    ConfigLoadResult reload;
    do
    {
        reload = await watcher.Reloads.ReadAsync( recovered.Token );
    } while ( reload.Config.Drawing.FontSize != 31 );

    Console.WriteLine( JsonSerializer.Serialize( new
    {
        Failures = failures,
        Reloads = count,
        CpuMilliseconds = cpu,
        RecoveredFontSize = reload.Config.Drawing.FontSize,
        RecoveredWithoutFileChange = restored.Config.Drawing.FontSize == 30
    } ) );
}
finally
{
    File.SetUnixFileMode( directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
}

file static class LocalNames
{
    internal const string PendingFonts = "--pending-fonts";

    internal const string Subscriptions = "--subscriptions";

    internal const string Unwatchable = "unwatchable";
}
