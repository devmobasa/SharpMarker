using System.Text.Json;
using SharpMarker.Config;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Processes;

/// <summary>Bounded startup lookup through compositor control tools. grim -l has no reliable focused-output contract.</summary>
public sealed class ActiveOutputLocator
{
    public async Task<string?> FindAsync( CancellationToken cancellationToken = default )
    {
        var command = !string.IsNullOrEmpty( Environment.GetEnvironmentVariable( EnvironmentNames.HYPRLANDINSTANCESIGNATURE ) )
            ?
            new[] { "hyprctl", CliOptions.J, "monitors" }
            : !string.IsNullOrEmpty( Environment.GetEnvironmentVariable( EnvironmentNames.SWAYSOCK ) )
                ? new[] { "swaymsg", CliOptions.T, LocalNames.GetOutputs, CliOptions.R }
                : null;

        if ( command is null )
        {
            return null;
        }

        var result = await new ProcessRunner( )
            .RunAsync( command[0], command[1..], new( TimeSpan.FromSeconds( 2 ), OutputBytes: 64 * 1024, Lifetime: ChildLifetime.Owned ),
                cancellationToken: cancellationToken )
            .ConfigureAwait( false );

        cancellationToken.ThrowIfCancellationRequested( );
        if ( !result.Success )
        {
            return null;
        }

        try
        {
            return FocusedName( result.Text );
        }
        catch ( JsonException )
        {
            return null;
        }
    }

    internal static string? FocusedName( string json )
    {
        using var document = JsonDocument.Parse( json );
        var focused = document
            .RootElement.EnumerateArray( )
            .Where( item => item.TryGetProperty( JsonFields.Focused, out var value ) &&
                            value.ValueKind == JsonValueKind.True &&
                            item.TryGetProperty( ConfigTokens.JsonFields.Name, out var name ) &&
                            name.ValueKind == JsonValueKind.String )
            .ToArray( );

        return focused.Length == 1
            ? focused[0]
                .GetProperty( ConfigTokens.JsonFields.Name )
                .GetString( )
            : null;
    }
}

file static class LocalNames
{
    internal const string GetOutputs = "get_outputs";
}
