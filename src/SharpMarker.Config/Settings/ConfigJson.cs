using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpMarker.Config;

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true, WriteIndented = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    AllowDuplicateProperties = false, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip )]
[JsonSerializable( typeof( AppConfig ) )]
[JsonSerializable( typeof( RenderProfileConfig ) )]
[JsonSerializable( typeof( BoardTemplateConfig ) )]
[JsonSerializable( typeof( UiPreferenceDocument ) )]
[JsonSerializable( typeof( RememberedValue<bool> ) )]
[JsonSerializable( typeof( RememberedValue<BadgePosition> ) )]
[JsonSerializable( typeof( RememberedValue<InputHudPosition> ) )]
[JsonSerializable( typeof( RememberedValue<ReplayFormat> ) )]
[JsonSerializable( typeof( RememberedValue<ReplayRange> ) )]
[JsonSerializable( typeof( RememberedValue<ReplayScope> ) )]
[JsonSerializable( typeof( RememberedValue<ReplaySpeed> ) )]
[JsonSerializable( typeof( ToolbarConfig ) )]
[JsonSerializable( typeof( DragToolsConfig ) )]
public partial class ConfigJson : JsonSerializerContext;
