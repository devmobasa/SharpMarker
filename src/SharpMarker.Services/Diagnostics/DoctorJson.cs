using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Diagnostics;

/// <summary>
/// The <c>--doctor --json</c> wire shape: camel-case members and kebab-case enum values, written by the overlay executable and read by
/// Settings, which ships with it.
/// </summary>
[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true, RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true, AllowDuplicateProperties = false,
    Converters =
    [
        typeof( ReachConverter ), typeof( CompositorConverter ), typeof( NeedConverter ), typeof( FeatureConverter ), typeof( ToolStateConverter ),
        typeof( CommandSourceConverter ), typeof( CommandsStateConverter ),
        typeof( PathIdConverter ), typeof( FileStateConverter ), typeof( HyprlandStateConverter )
    ] )]
[JsonSerializable( typeof( DoctorReport ) )]
[JsonSerializable( typeof( ReceivedCommandsReport ) )]
public partial class DoctorJson : JsonSerializerContext;

internal sealed class ReachConverter( ) : JsonStringEnumConverter<DoctorReach>( JsonNamingPolicy.KebabCaseLower, false );

internal sealed class CompositorConverter( ) : JsonStringEnumConverter<DoctorCompositorKind>( JsonNamingPolicy.KebabCaseLower, false );

internal sealed class NeedConverter( ) : JsonStringEnumConverter<DoctorNeed>( JsonNamingPolicy.KebabCaseLower, false );

internal sealed class FeatureConverter( ) : JsonStringEnumConverter<DoctorFeature>( JsonNamingPolicy.KebabCaseLower, false );

internal sealed class ToolStateConverter( ) : JsonStringEnumConverter<DoctorToolState>( JsonNamingPolicy.KebabCaseLower, false );

internal sealed class PathIdConverter( ) : JsonStringEnumConverter<DoctorPathId>( JsonNamingPolicy.KebabCaseLower, false );

internal sealed class FileStateConverter( ) : JsonStringEnumConverter<SetupFileState>( JsonNamingPolicy.KebabCaseLower, false );

internal sealed class HyprlandStateConverter( ) : JsonStringEnumConverter<DoctorHyprlandState>( JsonNamingPolicy.KebabCaseLower, false );
