namespace SharpMarker.Services.Persistence;

/// <summary>
/// The small line records stored beside sessions, an image folder's owner marker and a copy's admission journal: a header line that names
/// the record, then one field per line, joined by line feeds with none after the last.
/// </summary>
internal static class LineRecord
{
    private const char Separator = '\n';

    public static string Write( string header, string first, string second ) => string.Join( Separator, header, first, second );

    public static string Write( string header, string first, string second, string third, string fourth ) =>
        string.Join( Separator, header, first, second, third, fourth );

    /// <summary>The fields of <paramref name="text"/> when it is a <paramref name="header"/> record of exactly <paramref name="count"/> fields.</summary>
    public static string[]? Fields( string text, string header, int count )
    {
        var lines = text.Split( Separator );
        if ( lines.Length != count + 1 || lines[0] != header )
        {
            return null;
        }

        return lines[1..];
    }
}
