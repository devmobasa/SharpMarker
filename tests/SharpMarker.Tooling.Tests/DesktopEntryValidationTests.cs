using System.Diagnostics;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class DesktopEntryValidationTests
{
    [Fact]
    public async Task GeneratedBundleDesktopEntryPassesTheInstalledValidator( )
    {
        var validator = FindValidator( );
        Assert.SkipWhen( validator is null, "desktop-file-validate is not installed; desktop syntax validation skipped explicitly." );
        using var work = new Workspace( );
        ReleaseBundle.Integration( work.Root, "/opt/Sharp Marker/wayscriber" );
        var start = new ProcessStartInfo( validator! ) { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add( Path.Combine( work.Root, "integration/wayscriber.desktop" ) );
        using var process = Process.Start( start );
        Assert.NotNull( process );
        var output = process.StandardOutput.ReadToEndAsync( TestContext.Current.CancellationToken );
        var error = process.StandardError.ReadToEndAsync( TestContext.Current.CancellationToken );
        await process.WaitForExitAsync( TestContext.Current.CancellationToken );
        Assert.True( process.ExitCode == 0, await output + await error );
    }

    private static string? FindValidator( ) => (Environment.GetEnvironmentVariable( "PATH" ) ?? "")
        .Split( Path.PathSeparator )
        .Select( directory => Path.Combine( directory, "desktop-file-validate" ) )
        .FirstOrDefault( File.Exists );
}
