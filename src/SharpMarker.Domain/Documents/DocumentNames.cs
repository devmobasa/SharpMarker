namespace SharpMarker.Domain;

public static class DocumentNames
{
    public const int BoardNameCharacters = 64;

    public const int PageNameCharacters = 64;

    /// <summary>A prefix within the available UTF-16 units, keeping both halves of a supplementary character together.</summary>
    public static string Prefix( string value, int available )
    {
        if ( available <= 0 )
        {
            return string.Empty;
        }

        if ( available >= value.Length )
        {
            return value;
        }

        if ( char.IsSurrogatePair( value, available - 1 ) )
        {
            available--;
        }

        return value[..available];
    }
}
