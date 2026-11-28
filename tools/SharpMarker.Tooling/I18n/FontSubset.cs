using System.Runtime.InteropServices;
using System.Text;

namespace SharpMarker.Tooling;

/// <summary>Subsets a supplied local font through system HarfBuzz. Retains layout closure and refuses missing sample scalars.</summary>
public static partial class FontSubset
{
    public static byte[] Create( string fontFile, uint faceIndex, string text )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace( fontFile );

        ArgumentException.ThrowIfNullOrWhiteSpace( text );

        using var blob = new Handle( Native.BlobFromFile( fontFile ), Native.DestroyBlob );
        if ( faceIndex >= Native.FaceCount( blob ) )
        {
            throw new ArgumentOutOfRangeException( nameof( faceIndex ), "Face index is outside the supplied font collection." );
        }

        using var face = new Handle( Native.CreateFace( blob, faceIndex ), Native.DestroyFace );
        using var coverage = new Handle( Native.CreateSet( ), Native.DestroySet );
        Native.CollectUnicodes( face, coverage );
        using var input = new Handle( Native.CreateInput( ), Native.DestroyInput );
        AddScalars( input, coverage, text );
        var names = Native.InputSet( input, LocalNames.NameIdSet );
        Native.SetAddRange( names, LocalNames.FirstSourceNameId, LocalNames.LastSourceNameId );
        using var subset = new Handle( Native.Subset( face, input ), Native.DestroyFace );
        using var result = new Handle( Native.FaceBlob( subset ), Native.DestroyBlob );
        var pointer = Native.BlobData( result, out var length );
        if ( length == 0 || pointer == nint.Zero )
        {
            throw new InvalidDataException( "HarfBuzz produced an empty font subset." );
        }

        var bytes = new byte[checked(( int ) length)];
        Marshal.Copy( pointer, bytes, 0, bytes.Length );

        return bytes;
    }

    private static void AddScalars( Handle input, Handle coverage, string text )
    {
        // Borrowed from input, which stays alive until after subsetting. Line separators are not font glyphs.
        var set = Native.UnicodeSet( input );
        if ( set == nint.Zero )
        {
            throw new InvalidDataException( "HarfBuzz produced no unicode set." );
        }

        foreach ( var scalar in text.EnumerateRunes( ).Where( scalar => !Rune.IsControl( scalar ) ).Distinct( ) )
        {
            var value = ( uint ) scalar.Value;
            if ( Native.SetHas( coverage, value ) == 0 )
            {
                throw new InvalidDataException( $"The source font has no glyph for U+{value:X4}." );
            }

            Native.SetAdd( set, value );
        }
    }
}

file static class LocalNames
{
    // hb_subset_sets_t: HB_SUBSET_SETS_NAME_ID.
    internal const int NameIdSet = 4;

    internal const uint FirstSourceNameId = 0;

    internal const uint LastSourceNameId = 14;
}
