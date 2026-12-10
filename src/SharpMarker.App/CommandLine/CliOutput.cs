using System.Globalization;
using System.Text;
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

    internal static string EscapeValue( string value )
    {
        var escaped = new StringBuilder( value.Length );
        foreach ( var ch in value )
        {
            escaped.Append( ch switch
            {
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                _ when char.IsControl( ch ) || ch is '\u2028' or '\u2029' => $"\\u{(( int ) ch).ToString( UnicodeEscapeHex, CultureInfo.InvariantCulture )}",
                _ => ch.ToString( )
            } );
        }

        return escaped.ToString( );
    }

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

    private const string UnicodeEscapeHex = "x4";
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
[JsonSerializable( typeof( QuestionReport ) )]
[JsonSerializable( typeof( CaptureListing ) )]
[JsonSerializable( typeof( LatestCaptureReport ) )]
[JsonSerializable( typeof( SharpMarker.Services.Capture.CaptureBundle ) )]
[JsonSerializable( typeof( StatusReport ) )]
[JsonSerializable( typeof( StatusStopped ) )]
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
