using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

public sealed class EscapeTrace( string path )
{
    private long _offset;

    private string _partial = "";

    private bool _escaped;

    public bool Read( )
    {
        using var file = new FileStream( path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite );
        file.Seek( _offset, SeekOrigin.Begin );
        using var reader = new StreamReader( file );
        var lines = (_partial + reader.ReadToEnd( )).Split( '\n' );
        _offset = file.Position;
        _partial = lines[^1];
        foreach ( var line in lines.SkipLast( 1 ) )
        {
            var key = Regex.Match( line, LocalNames.WlKeyboardDKeyDSDS1S1 );
            if ( key.Success &&
                 key
                     .Groups[1]
                     .Value.Any( character => character != '0' ) )
            {
                _escaped = true;
            }
        }

        return _escaped;
    }
}

file static class LocalNames
{
    internal const string WlKeyboardDKeyDSDS1S1 = "wl_keyboard[#@]\\d+\\.key\\(\\d+,\\s*(\\d+),\\s*1,\\s*1\\)";
}
