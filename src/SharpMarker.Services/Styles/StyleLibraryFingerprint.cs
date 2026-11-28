using System.Text.Json;

namespace SharpMarker.Services.Styles;

/// <summary>Compares style libraries by value, through the canonical JSON the store writes.</summary>
public static class StyleLibraryFingerprint
{
    public static byte[] Canonical( StyleLibrary library ) =>
        JsonSerializer.SerializeToUtf8Bytes( StyleLibrarySerialization.WithWrittenSchema( library ), StyleLibrarySerialization.TypeInfo );

    public static bool Same( StyleLibrary first, StyleLibrary second ) => Canonical( first )
        .AsSpan( )
        .SequenceEqual( Canonical( second ) );
}
