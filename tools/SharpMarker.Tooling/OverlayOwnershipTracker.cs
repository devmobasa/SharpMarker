namespace SharpMarker.Tooling;

/// <summary>
/// Keeps the overlay readiness proof current without re-parsing the whole protocol trace before every input. Once the
/// overlay is proven mapped with keyboard ownership, only a few events can revoke that proof: a keyboard leave or new
/// enter, a null attach, a destroyed or closed surface, a reconnection, a new layer surface, a new configure or output
/// name. Ordinary frames (buffer attach, commit, frame and done) cannot. While ready, only the bytes appended since the
/// last check are scanned for those markers; any marker, a new trace file or a shorter file forces the full proof.
/// </summary>
public sealed class OverlayOwnershipTracker( string monitor, int width, int height )
{
    private static readonly string[] Revoking =
    [
        "leave(", "enter(", LocalNames.AttachNil, LocalNames.AttachNull, LocalNames.Destroy, LocalNames.Closed, "get_registry(", "get_layer_surface(",
        LocalNames.Configure, LocalNames.Name
    ];

    private const int Overlap = 64;

    private string _path = "";

    private long _offset;

    private string _tail = "";

    private OverlayReadiness _current = new( false, false, null );

    public int FullProofs { get; private set; }

    public OverlayReadiness Current( string path )
    {
        if ( path.Length == 0 || !File.Exists( path ) )
        {
            Reset( path );

            return _current;
        }

        using var file = new FileStream( path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete );
        if ( path != _path || file.Length < _offset )
        {
            Reset( path );
        }

        file.Seek( _offset, SeekOrigin.Begin );
        using var reader = new StreamReader( file );
        var appended = reader.ReadToEnd( );
        _offset = file.Position;
        var checkedLength = _tail.Length;
        var window = _tail + appended;
        _tail = window.Length > Overlap ? window[^Overlap..] : window;

        if ( _current is { Mapped: true, KeyboardOwned: true } && !Revoking.Any( marker => Appended( window, checkedLength, marker ) ) )
        {
            return _current;
        }

        FullProofs++;
        _current = OverlayProof.Read( File.ReadAllText( path ), monitor, width, height );

        return _current;
    }

    /// <summary>A marker counts when it ends in the new bytes; one wholly inside the already-checked tail was seen before.</summary>
    private static bool Appended( string window, int checkedLength, string marker )
    {
        var start = Math.Max( 0, checkedLength - marker.Length + 1 );

        return window.IndexOf( marker, start, StringComparison.Ordinal ) >= 0;
    }

    private void Reset( string path )
    {
        _path = path;
        _offset = 0;
        _tail = "";
        _current = new( false, false, null );
    }
}

file static class LocalNames
{
    internal const string AttachNil = ".attach(nil";

    internal const string AttachNull = ".attach(null";

    internal const string Closed = ".closed(";

    internal const string Configure = ".configure(";

    internal const string Destroy = ".destroy(";

    internal const string Name = ".name(";
}
