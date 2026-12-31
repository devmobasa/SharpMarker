using Wayscriber.Config.Storage;

namespace Wayscriber.Services.Tests;

internal static class ResolvedFolder
{
    /// <summary>
    /// Creates a temporary folder and returns its path without links, as the store names its files. The temporary folder of macOS is below
    /// the /var link to /private/var, so a path below it would never equal the one the store uses.
    /// </summary>
    internal static string Create( string prefix ) => NativeFiles.ResolvePath( Directory.CreateTempSubdirectory( prefix ).FullName );
}
