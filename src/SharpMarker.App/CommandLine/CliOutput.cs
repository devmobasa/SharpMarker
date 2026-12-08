using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace SharpMarker.App;

internal static class CliErrorCode
{
    internal const string Usage = "usage";

    internal const string NotRunning = "not-running";

    internal const string Refused = "refused";

    internal const string Unavailable = "unavailable";

    internal const string Permission = "permission";
}

internal static class CliOutput
{
    internal const int Version = 1;

    internal static string WithNextStep( string message, string next ) => $"{message}{Environment.NewLine}{next}";

    internal static int Fail( bool json, string code, string message, int exit, TextWriter? errors = null, TextWriter? output = null )
    {
        if ( json )
        {
            Write( output ?? Console.Out, new CliError( code, message ), context => context.CliError );
        }
        else
        {
            (errors ?? Console.Error).WriteLine( message );
        }

        return exit;
    }

    internal static void Write<T>( TextWriter output, T value, Func<CliJson, JsonTypeInfo<T>> type, bool? indented = null )
    {
        var info = type( (indented ?? !Console.IsOutputRedirected) ? CliJson.Indented : CliJson.Default );
        output.WriteLine( JsonSerializer.Serialize( value, info ) );
    }

    internal static string Token<T>( T value ) where T : Enum => JsonNamingPolicy.KebabCaseLower.ConvertName( value.ToString( ) );
}

internal sealed record CliSuccess
{
    public int Version => CliOutput.Version;
}

internal sealed record CliError( string Code, string Message )
{
    public int Version => CliOutput.Version;
}

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase )]
[JsonSerializable( typeof( JsonElement ) )]
[JsonSerializable( typeof( CliSuccess ) )]
[JsonSerializable( typeof( CliError ) )]
[JsonSerializable( typeof( CommandList ) )]
[JsonSerializable( typeof( RemoteCommandReport ) )]
[JsonSerializable( typeof( LanguageList ) )]
[JsonSerializable( typeof( KeymapReport ) )]
[JsonSerializable( typeof( ServiceListing ) )]
[JsonSerializable( typeof( SessionListing ) )]
internal sealed partial class CliJson : JsonSerializerContext
{
    internal static CliJson Indented { get; } = new( new JsonSerializerOptions
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    } );
}
