using System.Diagnostics;
using SharpMarker.Services.Processes;

namespace SharpMarker.DesktopPreview;

internal enum PreviewOpenKind { Folder, File, RevealFile, Page, ScreenCaptureSettings }

internal interface IPreviewLauncher
{
    Task OpenAsync( string target, PreviewOpenKind kind, CancellationToken stop );
}

/// <summary>Opens validated targets through the host, including capture folders in Windows Explorer.</summary>
internal sealed class PreviewLauncher( Func<IReadOnlyList<string>, CancellationToken, Task>? run = null ) : IPreviewLauncher
{
    public async Task OpenAsync( string target, PreviewOpenKind kind, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var windowsFolder = OperatingSystem.IsWindows( ) && kind is PreviewOpenKind.Folder or PreviewOpenKind.RevealFile;
        var arguments = Arguments( target, kind, windowsFolder );
        var launch = run ?? (windowsFolder ? OpenWindowsFolderAsync : RunOpenAsync);

        await launch( arguments, stop )
            .ConfigureAwait( false );
    }

    private static string[] Arguments( string target, PreviewOpenKind kind, bool windowsFolder )
    {
        if ( kind == PreviewOpenKind.ScreenCaptureSettings )
        {
            if ( target != CaptureNames.MacScreenRecordingSettings )
            {
                throw new ArgumentException( "Only Screen Recording settings can be opened by this action." );
            }

            return [target];
        }

        if ( kind == PreviewOpenKind.Page )
        {
            if ( !IsWebPage( target ) )
            {
                throw new ArgumentException( "Only absolute HTTPS pages without credentials can be opened." );
            }

            return [target];
        }

        if ( !Path.IsPathFullyQualified( target ) )
        {
            throw new ArgumentException( "Opening a file or folder requires an absolute path." );
        }

        var full = Path.GetFullPath( target );
        if ( kind == PreviewOpenKind.Folder )
        {
            if ( !Directory.Exists( full ) )
            {
                throw new DirectoryNotFoundException( full );
            }
        }
        else if ( !File.Exists( full ) )
        {
            throw new FileNotFoundException( "The file to open no longer exists.", full );
        }

        if ( kind == PreviewOpenKind.RevealFile )
        {
            return windowsFolder ? [Path.GetDirectoryName( full )!] : ["-R", full];
        }

        return [full];
    }

    private static bool IsWebPage( string target ) => Uri.TryCreate( target, UriKind.Absolute, out var uri ) &&
        uri.Scheme is LaunchNames.HttpsScheme && uri.Host.Length > 0 && uri.UserInfo.Length == 0;

    private static Task OpenWindowsFolderAsync( IReadOnlyList<string> arguments, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        using var process = Process.Start( new ProcessStartInfo( arguments[0] ) { UseShellExecute = true } );

        return Task.CompletedTask;
    }

    private static async Task RunOpenAsync( IReadOnlyList<string> arguments, CancellationToken stop )
    {
        var limits = new ProcessLimits( TimeSpan.FromSeconds( LaunchNames.OpenTimeoutSeconds ), OutputBytes: LaunchNames.OutputLimitBytes );
        var result = await new PreviewProcessRunner( )
            .RunAsync( LaunchNames.OpenExecutable, arguments, limits, cancellationToken: stop )
            .ConfigureAwait( false );
        stop.ThrowIfCancellationRequested( );
        if ( !result.Success )
        {
            throw new IOException( "macOS could not open the target: " + result.Error );
        }
    }

    private static class LaunchNames
    {
        internal const string OpenExecutable = "/usr/bin/open";

        internal const string HttpsScheme = "https";

        internal const int OpenTimeoutSeconds = 10;

        internal const int OutputLimitBytes = 4096;
    }
}
