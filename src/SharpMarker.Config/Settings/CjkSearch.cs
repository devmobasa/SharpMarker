using System.Text;

namespace SharpMarker.Config;

/// <summary>Word starts inside unspaced CJK text, expressed as UTF-16 positions at Unicode scalar boundaries.</summary>
public static class CjkSearch
{
    private const int FirstCjkRadical = 0x2E80;

    private const int LastCjkRadical = 0x2FFF;

    private const int FirstKana = 0x3040;

    private const int LastKana = 0x30FF;

    private const int FirstExtensionA = 0x3400;

    private const int LastExtensionA = 0x4DBF;

    private const int FirstHan = 0x4E00;

    private const int LastHan = 0x9FFF;

    private const int FirstHangul = 0xAC00;

    private const int LastHangul = 0xD7AF;

    private const int FirstCompatibilityHan = 0xF900;

    private const int LastCompatibilityHan = 0xFAFF;

    private const int FirstSupplementaryHan = 0x20000;

    private const int LastSupplementaryHan = 0x323AF;

    public static bool IsWordStart( string text, int position ) => Rune.TryGetRuneAt( text, position, out var rune ) && IsCjk( rune.Value );

    /// <summary>Keeps ordinary token-prefix matching and adds a prefix at each CJK scalar.</summary>
    public static bool HasWordPrefix( string text, string word )
    {
        if ( text.StartsWith( word, StringComparison.Ordinal ) )
        {
            return true;
        }

        if ( word.Length == 0 || !IsWordStart( word, 0 ) )
        {
            return false;
        }

        var from = 1;
        while ( from < text.Length )
        {
            var position = text.IndexOf( word, from, StringComparison.Ordinal );
            if ( position < 0 )
            {
                return false;
            }

            if ( IsWordStart( text, position ) )
            {
                return true;
            }

            from = position + 1;
        }

        return false;
    }

    private static bool IsCjk( int scalar ) => scalar is >= FirstCjkRadical and <= LastCjkRadical or >= FirstKana and <= LastKana or
        >= FirstExtensionA and <= LastExtensionA or >= FirstHan and <= LastHan or >= FirstHangul and <= LastHangul or
        >= FirstCompatibilityHan and <= LastCompatibilityHan or >= FirstSupplementaryHan and <= LastSupplementaryHan;
}
