using System.Globalization;

namespace SharpMarker.Proofs.Measurements;

/// <summary>Option handling the measurements share.</summary>
internal static class Measurement
{
    /// <summary>A measurement refuses a folder that already holds evidence, so receipts of different runs are never mixed.</summary>
    public static void RequireEmpty( string output )
    {
        if ( Directory
            .EnumerateFileSystemEntries( output )
            .Any( ) )
        {
            throw new ArgumentException( "Use a fresh, empty --output folder: " + output );
        }
    }

    /// <summary>A comma-separated option whose values must each be one of these, or the default when it is not given.</summary>
    public static IReadOnlyList<string> Choices( ProofOptions options, string name, IReadOnlyList<string> allowed, IReadOnlyList<string>? fallback = null )
    {
        if ( options.Arguments.Optional( name ) is not { } value )
        {
            return fallback ?? allowed;
        }

        var chosen = value.Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );
        if ( chosen.Length == 0 || chosen.Any( item => !allowed.Contains( item, StringComparer.Ordinal ) ) )
        {
            throw new ArgumentException( $"{name} takes a comma-separated list of {string.Join( ", ", allowed )}" );
        }

        return chosen;
    }

    /// <summary>A whole-number option, or its default when it is not given.</summary>
    public static int Count( ProofOptions options, string name, int fallback )
    {
        if ( options.Arguments.Optional( name ) is not { } value )
        {
            return fallback;
        }

        return int.TryParse( value, NumberStyles.None, CultureInfo.InvariantCulture, out var count )
            ? count
            : throw new ArgumentException( name + " takes a whole number" );
    }
}
