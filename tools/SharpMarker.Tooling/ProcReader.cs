using System.Globalization;
using System.Text;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public sealed record ProcessIdentity( int Pid, int Group, int Session, string Started, char State )
{
    internal int Parent { get; init; }
}

/// <summary>
/// A discovered daemon. Arguments are decoded leniently, so a non-UTF-8 byte never hides a daemon from discovery, stop or
/// in-use checks. A restart needs exact values: <see cref="ArgumentsExact"/> is false when an argument cannot be passed
/// back unchanged, and <see cref="UnrepresentableEnvironment"/> names environment entries a restart has to drop.
/// </summary>
public sealed record DaemonProcess(
    ProcessIdentity Identity,
    string Release,
    string[] Arguments,
    IReadOnlyDictionary<string, string> Environment,
    string Directory )
{
    public bool ArgumentsExact { get; init; } = true;

    public IReadOnlyList<string> UnrepresentableEnvironment { get; init; } = [];
}

public sealed class ProcReader( string root = "/proc" )
{
    // Identity and discovery decode leniently; values passed on to a replacement process must decode exactly.
    private static readonly UTF8Encoding Strict = new( false, true );

    private static readonly UTF8Encoding Lenient = new( false, false );

    public string Root { get; } = root;

    public IEnumerable<int> Pids => Directory
        .EnumerateDirectories( Root )
        .Order( StringComparer.Ordinal )
        .Select( Path.GetFileName )
        .Where( name => int.TryParse( name, NumberStyles.None, CultureInfo.InvariantCulture, out _ ) )
        .Select( name => int.Parse( name!, CultureInfo.InvariantCulture ) );

    public IReadOnlyList<DaemonProcess> FindDaemons( string releases, bool daemonsOnly = true, uint? user = null )
    {
        var releaseRoot = LinuxFiles.Resolve( releases );
        var found = new List<DaemonProcess>( );
        foreach ( var pid in Pids )
        {
            var candidate = ReadDaemon( pid, releaseRoot, daemonsOnly, user ?? LinuxFiles.CurrentUser );
            if ( candidate is not null )
            {
                found.Add( candidate );
            }
        }

        var byPid = found.ToDictionary( daemon => daemon.Identity.Pid );

        return found
            .Where( daemon => !IsForkedDaemon( daemon, byPid ) )
            .ToArray( );
    }

    /// <summary>A child inherits its parent's executable and arguments until exec; only the parent owns the daemon.</summary>
    private static bool IsForkedDaemon( DaemonProcess daemon, IReadOnlyDictionary<int, DaemonProcess> byPid )
    {
        if ( daemon.Arguments.Length == 0 || !daemon.ArgumentsExact || !byPid.TryGetValue( daemon.Identity.Parent, out var parent ) )
        {
            return false;
        }

        // Lenient decoding can make different argument bytes look equal; only exact arguments establish an inherited match.
        return parent.ArgumentsExact && daemon.Release == parent.Release && daemon.Arguments.SequenceEqual( parent.Arguments, StringComparer.Ordinal );
    }

    public IReadOnlyList<string> FindReleasesInUse( string releases )
    {
        var root = LinuxFiles.Resolve( releases );

        return Pids
            .Select( pid => ReadRelease( pid, root, LinuxFiles.CurrentUser ) )
            .OfType<string>( )
            .Distinct( StringComparer.Ordinal )
            .Order( StringComparer.Ordinal )
            .ToArray( );
    }

    private string? ReadRelease( int pid, string releases, uint user )
    {
        try
        {
            if ( LinuxFiles.Read( Entry( pid, "" ) )
                     .User !=
                 user )
            {
                return null;
            }

            var executable = new FileInfo( Entry( pid, "exe" ) ).LinkTarget ?? "";
            if ( executable.EndsWith( " (deleted)", StringComparison.Ordinal ) )
            {
                executable = executable[..^10];
            }

            var release = Path.GetDirectoryName( executable );
            if ( Path.GetFileName( executable ) != ConfigTokens.ProtocolNames.AppId || release is null )
            {
                return null;
            }

            var installed = Path.GetDirectoryName( release ) == releases &&
                            Path
                                .GetFileName( release )
                                .StartsWith( LocalNames.Release, StringComparison.Ordinal );

            return installed ? release : null;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }
    }

    public ProcessIdentity? Identity( int pid )
    {
        try
        {
            var stat = File.ReadAllText( Entry( pid, "stat" ) );
            var end = stat.LastIndexOf( ") ", StringComparison.Ordinal );
            if ( end < 0 )
            {
                return null;
            }

            var fields = stat[(end + 2)..]
                .Split( ( char[]? ) null, StringSplitOptions.RemoveEmptyEntries );

            if ( fields.Length < 20 )
            {
                return null;
            }

            var group = int.Parse( fields[2], CultureInfo.InvariantCulture );
            var session = int.Parse( fields[3], CultureInfo.InvariantCulture );
            var parent = int.Parse( fields[LocalNames.ParentField], CultureInfo.InvariantCulture );

            return new( pid, group, session, fields[19], fields[0][0] ) { Parent = parent };
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or FormatException )
        {
            return null;
        }
    }

    public Dictionary<string, string> Environment( int pid ) => ReadEnvironment( pid ).Values;

    /// <summary>Entries that are not valid UTF-8 cannot be passed on unchanged; they are named leniently instead.</summary>
    private (Dictionary<string, string> Values, string[] Unrepresentable) ReadEnvironment( int pid )
    {
        var values = new Dictionary<string, string>( StringComparer.Ordinal );
        var unrepresentable = new List<string>( );
        foreach ( var entry in NulEntries( Entry( pid, "environ" ) ) )
        {
            var separator = Array.IndexOf( entry, ( byte ) '=' );
            if ( separator <= 0 )
            {
                continue;
            }

            if ( !TryDecode( entry, out var text ) )
            {
                unrepresentable.Add( Lenient.GetString( entry, 0, separator ) );

                continue;
            }

            var split = text.IndexOf( '=' );
            values[text[..split]] = text[(split + 1)..];
        }

        return (values, unrepresentable.ToArray( ));
    }

    /// <summary>False for a moment while the process is inside exec, when its environment reads empty.</summary>
    public bool HasEnvironment( int pid ) => NulBytes( Entry( pid, "environ" ) )
                                                 .Length >
                                             0;

    public bool HasRunToken( int pid, string token )
    {
        var marker = Encoding.UTF8.GetBytes( OwnedSessions.TokenVariable + "=" + token );
        var prefix = Encoding.UTF8.GetBytes( OwnedSessions.AncestorsVariable + "=" );
        var tokenBytes = Encoding.UTF8.GetBytes( token );
        var bytes = NulBytes( Entry( pid, "environ" ) );
        var start = 0;
        for ( var index = 0; index <= bytes.Length; index++ )
        {
            if ( index < bytes.Length && bytes[index] != 0 )
            {
                continue;
            }

            var entry = bytes.AsSpan( start, index - start );
            if ( entry.SequenceEqual( marker ) )
            {
                return true;
            }

            if ( entry.StartsWith( prefix ) && ContainsAncestor( entry[prefix.Length..], tokenBytes ) )
            {
                return true;
            }

            start = index + 1;
        }

        return false;
    }

    private static bool ContainsAncestor( ReadOnlySpan<byte> values, ReadOnlySpan<byte> token )
    {
        while ( !values.IsEmpty )
        {
            var end = values.IndexOf( ( byte ) ',' );
            if ( end < 0 )
            {
                end = values.Length;
            }

            if ( values[..end]
                .SequenceEqual( token ) )
            {
                return true;
            }

            values = end == values.Length ? [] : values[(end + 1)..];
        }

        return false;
    }

    public string Entry( int pid, string file ) => Path.Combine( Root, pid.ToString( CultureInfo.InvariantCulture ), file );

    private DaemonProcess? ReadDaemon( int pid, string releases, bool onlyDaemons, uint user )
    {
        try
        {
            var release = ReadRelease( pid, releases, user );
            if ( release is null )
            {
                return null;
            }

            var raw = NulEntries( Entry( pid, "cmdline" ) )
                .Skip( 1 )
                .ToArray( );

            var arguments = raw
                .Select( argument => Lenient.GetString( argument ) )
                .ToArray( );

            var daemon = arguments
                .TakeWhile( argument => argument != LocalNames.Character002DCharacter002D )
                .Any( argument => argument is LocalNames.Daemon or LocalNames.D );

            if ( onlyDaemons && !daemon )
            {
                return null;
            }

            var identity = Identity( pid );
            if ( identity is null )
            {
                return null;
            }

            var (environment, unrepresentable) = ReadEnvironment( pid );
            var directory = new DirectoryInfo( Entry( pid, "cwd" ) ).LinkTarget ?? "/";

            return new( identity, release, daemon ? arguments : [], environment, directory )
            {
                ArgumentsExact = raw.All( argument => TryDecode( argument, out _ ) ),
                UnrepresentableEnvironment = unrepresentable
            };
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }
    }

    private static byte[] NulBytes( string path )
    {
        using var source = File.OpenRead( path );
        using var bytes = new MemoryStream( );
        var buffer = new byte[8192];
        int count;
        while ( (count = source.Read( buffer )) > 0 )
        {
            if ( bytes.Length + count > 1024 * 1024 )
            {
                throw new IOException( "Process metadata exceeds its safety bound." );
            }

            bytes.Write( buffer, 0, count );
        }

        return bytes.ToArray( );
    }

    private static bool TryDecode( byte[] bytes, out string text )
    {
        try
        {
            text = Strict.GetString( bytes );

            return true;
        }
        catch ( DecoderFallbackException )
        {
            text = "";

            return false;
        }
    }

    private static List<byte[]> NulEntries( string path )
    {
        var bytes = NulBytes( path );
        var entries = new List<byte[]>( );
        var start = 0;
        for ( var index = 0; index < bytes.Length; index++ )
        {
            if ( bytes[index] == 0 )
            {
                entries.Add( bytes[start..index] );
                start = index + 1;
            }
        }

        if ( start < bytes.Length )
        {
            entries.Add( bytes[start..] );
        }

        return entries;
    }
}

file static class LocalNames
{
    internal const int ParentField = 1;

    internal const string Character002DCharacter002D = "--";

    internal const string D = "-d";

    internal const string Daemon = "--daemon";

    internal const string Release = "release.";
}
