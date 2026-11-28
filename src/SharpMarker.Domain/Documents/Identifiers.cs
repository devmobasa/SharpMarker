namespace SharpMarker.Domain;

public readonly record struct ShapeId( Guid Value )
{
    public static ShapeId New( ) => new( Guid.CreateVersion7( ) );
}

public readonly record struct SceneId( Guid Value )
{
    public static SceneId New( ) => new( Guid.CreateVersion7( ) );
}

public readonly record struct GroupId( Guid Value )
{
    public static GroupId New( ) => new( Guid.CreateVersion7( ) );
}

public readonly record struct AssetId
{
    public string Sha256Hex { get; }

    public AssetId( string sha256Hex )
    {
        if ( sha256Hex is null or { Length: not 64 } || !sha256Hex.All( char.IsAsciiHexDigit ) )
        {
            throw new ArgumentException( "Asset ids must be SHA-256 hex digests.", nameof( sha256Hex ) );
        }

        Sha256Hex = sha256Hex.ToLowerInvariant( );
    }
}
