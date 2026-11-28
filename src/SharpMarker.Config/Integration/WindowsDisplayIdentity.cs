using System.Text.Json.Serialization;

namespace SharpMarker.Config;

/// <summary>Current Windows display metadata. Bounds are in physical desktop pixels and can have a negative origin.</summary>
public sealed record WindowsDisplayIdentity( WindowsDisplayIdentityStatus Status, string? TargetId, MonitorRect Bounds, bool IsPrimary );

[JsonConverter( typeof( JsonStringEnumConverter<WindowsDisplayIdentityStatus> ) )]
public enum WindowsDisplayIdentityStatus
{
    Unavailable,
    Identified,
    Mirrored,
    Ambiguous
}

/// <summary>The opaque target-path ID identifies a display. The saved label is only for showing a disconnected choice.</summary>
public readonly record struct WindowsDisplayPreference( string TargetId, string Label )
{
    public string Encode( ) => $"{Prefix}{TargetId}|{Label}";

    public static bool TryParse( string? value, out WindowsDisplayPreference preference )
    {
        preference = default;
        if ( value is null || !value.StartsWith( Prefix, StringComparison.OrdinalIgnoreCase ) )
        {
            return false;
        }

        var start = Prefix.Length;
        var label = start + TargetIdLength;
        if ( value.Length <= label || value[label] != '|' || !IsTargetId( value.AsSpan( start, TargetIdLength ) ) )
        {
            return false;
        }

        preference = new( value[start..label], value[(label + 1)..] );

        return true;
    }

    public static bool IsTargetId( ReadOnlySpan<char> value ) =>
        value.Length == TargetIdLength && !value.ContainsAnyExcept( "0123456789abcdefABCDEF" );

    private const string Prefix = "windows-monitor-v1:";

    private const int TargetIdLength = 64;
}
