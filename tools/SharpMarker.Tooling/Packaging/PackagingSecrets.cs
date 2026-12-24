using System.Collections;
using System.Text;

namespace SharpMarker.Tooling;

/// <summary>Shared helpers for private temporary folders, <c>0600</c>/<c>0700</c> secret files, and environment-scoped executables.</summary>
internal static class PackagingSecrets
{
    internal const UnixFileMode PrivateFileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    internal const UnixFileMode PrivateDirectoryMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    internal static readonly UTF8Encoding Utf8NoBom = new( encoderShouldEmitUTF8Identifier: false );

    internal sealed class PrivateTempDirectory : IDisposable
    {
        public PrivateTempDirectory( string prefix = ProtocolNames.Smtool )
        {
            RequireLinux( );

            Root = Directory.CreateTempSubdirectory( prefix ).FullName;
            FileModes.Set( Root, PrivateDirectoryMode );
        }

        public string Root { get; }

        public void Dispose( )
        {
            if ( Directory.Exists( Root ) )
            {
                Directory.Delete( Root, recursive: true );
            }
        }
    }

    internal static void RequireLinux( )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( LocalNames.LinuxOnly );
        }
    }

    internal static string CreatePrivateDirectory( string path )
    {
        RequireLinux( );

        Directory.CreateDirectory( path );
        FileModes.Set( path, PrivateDirectoryMode );

        return path;
    }

    internal static void WriteSecretFile( string path, string content ) => WriteSecretBytes( path, Utf8NoBom.GetBytes( content ) );

    internal static void WriteSecretBytes( string path, byte[] content )
    {
        ArgumentNullException.ThrowIfNull( content );

        RequireLinux( );

        WriteWithMode( path, content, PrivateFileMode );
    }

    internal static void WriteExecutableScript( string path, string content )
    {
        RequireLinux( );

        WriteWithMode( path, Utf8NoBom.GetBytes( content ), PrivateDirectoryMode );
    }

    internal static string EnsureTrailingNewline( string value ) => value.EndsWith( '\n' ) ? value : $"{value}\n";

    internal static string RequireSetting( IReadOnlyDictionary<string, string> environment, string name )
    {
        ArgumentNullException.ThrowIfNull( environment );

        var value = environment.GetValueOrDefault( name );
        if ( string.IsNullOrWhiteSpace( value ) )
        {
            throw new InvalidOperationException( $"Missing required environment variable: {name}" );
        }

        return value;
    }

    internal static Dictionary<string, string> CurrentEnvironment( )
    {
        var environment = new Dictionary<string, string>( StringComparer.Ordinal );
        foreach ( DictionaryEntry entry in Environment.GetEnvironmentVariables( ) )
        {
            if ( entry.Key is string key && entry.Value is string value )
            {
                environment[key] = value;
            }
        }

        return environment;
    }

    internal static string? FindExecutable( string name, IReadOnlyDictionary<string, string> environment )
    {
        ArgumentNullException.ThrowIfNull( environment );

        if ( string.IsNullOrWhiteSpace( name ) )
        {
            return null;
        }

        if ( Path.IsPathFullyQualified( name ) || name.Contains( Path.DirectorySeparatorChar ) )
        {
            return File.Exists( name ) ? Path.GetFullPath( name ) : null;
        }

        var path = environment.GetValueOrDefault( LocalNames.PathVariable, "" );
        var directories = path.Split( Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries );
        foreach ( var directory in directories )
        {
            var candidate = Path.Combine( directory, name );
            if ( File.Exists( candidate ) )
            {
                return candidate;
            }
        }

        return null;
    }

    internal static string ShellQuote( string value ) => $"'{value.Replace( "'", "'\\''", StringComparison.Ordinal )}'";

    private static void WriteWithMode( string path, byte[] content, UnixFileMode mode )
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.Create,
            Access = FileAccess.Write,
            Share = FileShare.None
        };

        if ( OperatingSystem.IsLinux( ) )
        {
            options.UnixCreateMode = mode;
        }

        using var stream = new FileStream( path, options );
        stream.Write( content );
    }
}

file static class LocalNames
{
    internal const string LinuxOnly = "Release packaging runs on Linux.";

    internal const string PathVariable = "PATH";
}
