using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace SharpMarker.Services.Portals;

/// <summary>Parses the <c>file://</c> URIs a file chooser returns into local paths.</summary>
/// <remarks>
/// Only local <c>file</c> URIs are accepted: an empty or <c>localhost</c> authority, an absolute path,
/// no query or fragment. Percent escapes are decoded as UTF-8 bytes; the result is a path to be treated
/// as data, never interpreted by a shell. Document-portal paths under <c>/run/user/&lt;uid&gt;/doc/</c>
/// are ordinary local paths. Invalid escapes, NUL, control characters and non-UTF-8 names are refused.
/// </remarks>
internal static class LocalFileUri
{
    private const string Scheme = "file://";

    /// <summary>Returns the decoded absolute path of a local file URI, or a reason for refusing it.</summary>
    public static bool TryGetPath( string uri, [NotNullWhen( true )] out string? path, [NotNullWhen( false )] out string? error )
    {
        ArgumentNullException.ThrowIfNull( uri );
        path = null;
        if ( !uri.StartsWith( Scheme, StringComparison.OrdinalIgnoreCase ) )
        {
            error = "The file chooser returned a URI that is not a local file.";

            return false;
        }

        var rest = uri.AsSpan( Scheme.Length );
        var slash = rest.IndexOf( '/' );
        var authority = slash < 0 ? rest : rest[..slash];
        if ( slash < 0 || !(authority.IsEmpty || authority.Equals( "localhost", StringComparison.OrdinalIgnoreCase )) )
        {
            error = "The file chooser returned a file URI without a local absolute path.";

            return false;
        }

        var encoded = rest[slash..];
        var bytes = new List<byte>( encoded.Length );
        Span<byte> utf8 = stackalloc byte[4];
        for ( var index = 0; index < encoded.Length; index++ )
        {
            var character = encoded[index];
            if ( character == '%' )
            {
                if ( index + 2 >= encoded.Length ||
                     !byte.TryParse( encoded.Slice( index + 1, 2 ), System.Globalization.NumberStyles.AllowHexSpecifier, null, out var value ) )
                {
                    error = "The file URI has an invalid percent escape.";

                    return false;
                }

                bytes.Add( value );
                index += 2;
            }
            else if ( character is '?' or '#' || char.IsControl( character ) )
            {
                error = "The file URI has a query, fragment or control character.";

                return false;
            }
            else
            {
                if ( Rune.DecodeFromUtf16( encoded[index..], out var rune, out var consumed ) != System.Buffers.OperationStatus.Done )
                {
                    error = "The file URI is not valid text.";

                    return false;
                }

                bytes.AddRange( utf8[..rune.EncodeToUtf8( utf8 )] );
                index += consumed - 1;
            }
        }

        if ( bytes.Contains( 0 ) )
        {
            error = "The file URI contains NUL.";

            return false;
        }

        try
        {
            path = new UTF8Encoding( encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true ).GetString( [.. bytes] );
        }
        catch ( DecoderFallbackException )
        {
            error = "The file name is not valid UTF-8.";

            return false;
        }

        if ( path.Any( char.IsControl ) )
        {
            path = null;
            error = "The file name contains a control character.";

            return false;
        }

        error = null;

        return true;
    }
}
