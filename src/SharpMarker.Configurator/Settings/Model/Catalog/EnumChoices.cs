using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>Configuration enum choices use the generated serializer's tokens, including renamed members.</summary>
internal static class EnumChoices
{
    internal static string[] SerializedTokens( Type type )
    {
        var metadata = ConfigJson.Default.GetTypeInfo( type )!;

        // Underlying values avoid constructing an enum array at runtime, which requires dynamic code under Native AOT.
        return Enum.GetValuesAsUnderlyingType( type )
            .Cast<object>( )
            .Select( value => Enum.ToObject( type, value ) )
            .Select( value => JsonSerializer.SerializeToElement( value, metadata ).GetString( )! )
            .ToArray( );
    }
}
