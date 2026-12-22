using System.Globalization;

namespace SharpMarker.Services.Processes;

/// <summary>
/// The compositor's listening socket, remembered when the daemon starts. The kernel numbers each socket and lists it while it is open, also
/// after its file is deleted or replaced. The compositor a daemon belongs to has therefore ended only when that number is gone. A socket that
/// cannot be found at the start is not remembered, and then nothing says that the compositor ended.
/// </summary>
public sealed class DisplaySocket
{
    private const string SocketTable = "/proc/net/unix";

    private const string InheritedConnection = "WAYLAND_SOCKET";

    private const string RuntimeDirectory = "XDG_RUNTIME_DIR";

    /// <summary>The columns before the path - number, references, protocol, flags, type, state and the socket's own number.</summary>
    private const int PathColumn = 7;

    private const int FlagsColumn = 3;

    private const int SocketNumberColumn = 6;

    /// <summary>The kernel's flag for a socket that accepts connections. An accepted connection has the same path, but not this flag.</summary>
    private const uint AcceptsConnections = 0x10000;

    private readonly string _path;

    private readonly string _socket;

    private readonly string _table;

    private DisplaySocket( string path, string socket, string table )
    {
        _path = path;
        _socket = socket;
        _table = table;
    }

    /// <summary>Whether the remembered compositor closed its socket. False when that cannot be read.</summary>
    public bool HasEnded => Listening( _table, _path ) is { } sockets && !sockets.Contains( _socket );

    /// <summary>Whether the remembered compositor ended and no other one listens at its path, so no overlay can open there.</summary>
    public bool IsLost => Listening( _table, _path ) is { Count: 0 };

    /// <summary>The socket this process's environment names; null when it names none, or when it is not one socket that listens now.</summary>
    public static DisplaySocket? Remember( Func<string, string?> environment, string table = SocketTable )
    {
        if ( environment( InheritedConnection ) is { Length: > 0 } || environment( Config.EnvironmentNames.WAYLANDDISPLAY ) is not { Length: > 0 } display )
        {
            return null;
        }

        var path = Path.Combine( environment( RuntimeDirectory ) ?? "", display );
        if ( !Path.IsPathRooted( path ) || Listening( table, path ) is not [var socket] )
        {
            return null;
        }

        return new( path, socket, table );
    }

    /// <summary>The numbers of the sockets that listen at <paramref name="path"/>; null when the kernel's list cannot be read.</summary>
    private static List<string>? Listening( string table, string path )
    {
        var sockets = new List<string>( );
        try
        {
            foreach ( var line in File.ReadLines( table ) )
            {
                var columns = line.Split( ' ', PathColumn + 1, StringSplitOptions.RemoveEmptyEntries );
                if ( columns.Length > PathColumn && columns[PathColumn] == path && AcceptsConnection( columns[FlagsColumn] ) )
                {
                    sockets.Add( columns[SocketNumberColumn] );
                }
            }
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }

        return sockets;
    }

    private static bool AcceptsConnection( string flags ) =>
        uint.TryParse( flags, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value ) && (value & AcceptsConnections) != 0;
}
