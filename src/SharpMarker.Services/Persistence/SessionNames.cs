using System.Diagnostics.CodeAnalysis;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// The one rule for a session's name, whether it names the file, labels the catalogue entry or is the name a saved session carries: at
/// most <see cref="MaximumLength"/> characters, not blank, and no control characters.
/// </summary>
public static class SessionNames
{
    public const int MaximumLength = 64;

    public static bool IsValid( [NotNullWhen( true )] string? name ) =>
        !string.IsNullOrWhiteSpace( name ) && name.Length <= MaximumLength && !name.Any( char.IsControl );
}
