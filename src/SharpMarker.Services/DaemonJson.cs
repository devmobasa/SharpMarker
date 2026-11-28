using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpMarker.Services;

/// <summary>
/// The daemon's diagnostics socket reply: the commands it received, its frame timings and the toggle shortcut. Its options are the doctor
/// report's, so a reply has the bytes it had when <c>DoctorJson</c> wrote it, and the doctor report carries the same reply inside it.
/// </summary>
[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true, AllowDuplicateProperties = false,
    Converters = [typeof( CommandSourceConverter ), typeof( CommandsStateConverter )] )]
[JsonSerializable( typeof( ReceivedCommandsReport ) )]
public partial class DaemonJson : JsonSerializerContext;

internal sealed class CommandSourceConverter( ) : JsonStringEnumConverter<ReceivedCommandSource>( JsonNamingPolicy.KebabCaseLower, false );

internal sealed class CommandsStateConverter( ) : JsonStringEnumConverter<ReceivedCommandsState>( JsonNamingPolicy.KebabCaseLower, false );
