using System.Runtime.CompilerServices;
using System.Text;

namespace SharpMarker.TestSupport;

/// <summary>
/// Compares text with a <c>Owner.Member.verified.txt</c> file beside the test source. A mismatch or a missing golden writes the actual
/// text to the matching <c>.received.txt</c> file, so accepting a change is a rename; a match removes a stale one.
/// </summary>
public static class GoldenFile
{
    private const string VerifiedSuffix = ".verified.txt";

    private const string ReceivedSuffix = ".received.txt";

    private static readonly UTF8Encoding Utf8WithMark = new( encoderShouldEmitUTF8Identifier: true );

    /// <summary>Asserts that <paramref name="actual"/> equals the golden file named after <paramref name="owner"/> and the calling test.</summary>
    public static void AssertMatches( string actual, string owner, [CallerMemberName] string member = "", [CallerFilePath] string source = "" )
    {
        var directory = Path.GetDirectoryName( source );
        if ( string.IsNullOrEmpty( directory ) )
        {
            throw new InvalidOperationException( $"The test source path '{source}' has no directory." );
        }

        var name = owner + "." + member;
        var verified = Path.Combine( directory, name + VerifiedSuffix );
        var received = Path.Combine( directory, name + ReceivedSuffix );
        var normalized = Normalize( actual );

        if ( IsVerified( verified, normalized ) )
        {
            File.Delete( received );

            return;
        }

        File.WriteAllText( received, normalized, Utf8WithMark );
        Assert.True( File.Exists( verified ), $"No golden file exists yet; review and rename {received} to {verified}." );
        Assert.Equal( Normalize( File.ReadAllText( verified ) ), normalized );
    }

    private static bool IsVerified( string path, string normalized )
    {
        if ( !File.Exists( path ) )
        {
            return false;
        }

        return Normalize( File.ReadAllText( path ) ) == normalized;
    }

    private static string Normalize( string text ) => text.Replace( "\r\n", "\n", StringComparison.Ordinal );
}
