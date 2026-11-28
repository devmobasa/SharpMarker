using System.ComponentModel;
using System.Diagnostics;
using SharpMarker.Config.Storage;

namespace SharpMarker.Services.Portals;

/// <summary>Opens folders in File Explorer for the Windows preview's Settings.</summary>
public static class WindowsFolderOpener
{
    /// <summary>Opens the folder that holds <paramref name="file"/>.</summary>
    public static FolderRevealOutcome Reveal( string file, CancellationToken stop )
    {
        try
        {
            var folder = Path.GetDirectoryName( Path.GetFullPath( file ) );
            if ( folder is null || !Directory.Exists( folder ) )
            {
                return FolderRevealOutcome.Failed;
            }

            stop.ThrowIfCancellationRequested( );

            return Launch( folder );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException or Win32Exception )
        {
            Console.Error.WriteLine( error.Message );

            return FolderRevealOutcome.Failed;
        }
    }

    /// <summary>Opens <paramref name="folder"/> once Windows storage admits it as a directory.</summary>
    public static FolderRevealOutcome Open( string folder )
    {
        try
        {
            using var directory = NativeFiles.OpenDirectory( folder );

            return Launch( folder );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException or Win32Exception )
        {
            Console.Error.WriteLine( $"Could not open the Windows folder: {error.GetType( ).Name}" );

            return FolderRevealOutcome.Failed;
        }
    }

    private static FolderRevealOutcome Launch( string folder )
    {
        using var process = Process.Start( new ProcessStartInfo( folder ) { UseShellExecute = true } );

        return FolderRevealOutcome.Opened;
    }
}
