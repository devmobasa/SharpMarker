using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using SharpMarker.Domain;

namespace SharpMarker.Services.Styles;

/// <summary>Omit absent labels without putting storage annotations on the drawing model or changing existing null fields.</summary>
internal static class StyleLibrarySerialization
{
    internal static JsonTypeInfo<StyleLibrary> TypeInfo { get; } = Create( );

    internal static StyleLibrary WithWrittenSchema( StyleLibrary library )
    {
        var labelled = library.Palettes.Any( palette => palette.Labels is not null );
        var schema = labelled ? StyleLibrary.CurrentSchemaVersion : StyleLibrary.UnlabelledSchemaVersion;

        return library with { SchemaVersion = schema };
    }

    private static JsonTypeInfo<StyleLibrary> Create( )
    {
        var options = new JsonSerializerOptions( StyleLibraryJson.Default.Options )
        {
            TypeInfoResolver = StyleLibraryJson.Default.WithAddedModifier( OmitAbsentLabels )
        };

        return ( JsonTypeInfo<StyleLibrary> ) options.GetTypeInfo( typeof( StyleLibrary ) );
    }

    private static void OmitAbsentLabels( JsonTypeInfo type )
    {
        if ( type.Type != typeof( ColorPalette ) )
        {
            return;
        }

        foreach ( var property in type.Properties )
        {
            if ( property.Name == LocalNames.Labels )
            {
                property.ShouldSerialize = ( _, value ) =>
                    value is ImmutableArray<string> { IsDefaultOrEmpty: false };
            }
        }
    }
}

file static class LocalNames
{
    internal const string Labels = "labels";
}
