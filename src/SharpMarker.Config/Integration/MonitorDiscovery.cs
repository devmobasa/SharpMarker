using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpMarker.Config;

/// <summary>A connected output's copied metadata and App's role resolution. The id lasts only for this discovery connection.</summary>
public sealed record ConnectedOutput( uint Id, string? Name, string? Description, string? Make, string? Model, MonitorRect? Logical,
    double Scale, string? Role, bool CanJoin )
{
    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public WindowsDisplayIdentity? WindowsIdentity { get; init; }
}

public readonly record struct MonitorRect( int X, int Y, int Width, int Height );

/// <summary>
/// The initial discovery payload and subsequent replacements, never authored settings. The Windows preview also reports itself in each one,
/// so the newest snapshot says what holds now.
/// </summary>
public sealed record MonitorDiscovery( int Version, bool Available, ImmutableArray<ConnectedOutput> Outputs )
{
    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public string? WindowsPreviewReport { get; init; }

    /// <summary>
    /// The default session file whose live lease the Windows preview holds as it sends this snapshot, or null when it holds none. Settings
    /// takes that lease for its owner's, not another instance's, only while the newest snapshot names the file.
    /// </summary>
    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public string? WindowsHeldSession { get; init; }
}

/// <summary>The draft whose roles App resolves against its discovery connection, without saving or applying it.</summary>
public sealed record MonitorDiscoveryRequest( int Version, MonitorsConfig Monitors );

/// <summary>Versioned, newline-delimited messages on the Settings owner pipe. Unknown versions are refused.</summary>
public static class MonitorDiscoveryProtocol
{
    public const int Version = 1;

    public const int MaximumLineCharacters = 256 * 1024;

    public static async Task FollowAsync( Stream input, Action<MonitorDiscovery> update, CancellationToken stop )
    {
        using var reader = new StreamReader( input, leaveOpen: true );
        while ( await reader.ReadLineAsync( stop ).ConfigureAwait( false ) is { } line )
        {
            if ( line.Length > MaximumLineCharacters )
            {
                throw new IOException( "Settings monitor message exceeds the protocol limit." );
            }

            if ( Read( line ) is { } discovery )
            {
                update( discovery );
            }
        }
    }

    public static string Write( MonitorDiscovery value ) => JsonSerializer.Serialize( value, MonitorDiscoveryJson.Default.MonitorDiscovery );

    public static string Write( MonitorDiscoveryRequest value ) => JsonSerializer.Serialize( value, MonitorDiscoveryJson.Default.MonitorDiscoveryRequest );

    public static MonitorDiscovery? Read( string line )
    {
        try
        {
            var value = JsonSerializer.Deserialize( line, MonitorDiscoveryJson.Default.MonitorDiscovery );

            return value is { Version: Version } && !value.Outputs.IsDefault ? value : null;
        }
        catch ( JsonException )
        {
            return null;
        }
    }

    public static MonitorDiscoveryRequest? ReadRequest( string line )
    {
        try
        {
            var value = JsonSerializer.Deserialize( line, MonitorDiscoveryJson.Default.MonitorDiscoveryRequest );

            return value is { Version: Version, Monitors: not null } ? value : null;
        }
        catch ( JsonException )
        {
            return null;
        }
    }
}

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow )]
[JsonSerializable( typeof( MonitorDiscovery ) )]
[JsonSerializable( typeof( MonitorDiscoveryRequest ) )]
internal partial class MonitorDiscoveryJson : JsonSerializerContext;
