using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>The small value rules the settings sections normalize with.</summary>
internal static class ConfigValues
{
    /// <summary>The original record when normalizing changed nothing, so a section an edit left alone stays the same instance.</summary>
    internal static T Same<T>( T original, T normalized ) where T : class, IEquatable<T> => normalized.Equals( original ) ? original : normalized;

    /// <summary>The original array when normalizing kept every item as it was, so the record that holds it can compare equal.</summary>
    internal static ImmutableArray<T> Kept<T>( ImmutableArray<T> original, ImmutableArray<T> normalized ) =>
        !original.IsDefault && original.SequenceEqual( normalized ) ? original : normalized;

    /// <summary>
    /// Whether two arrays hold equal items in the same order. An array never set differs from every set one, the empty one too: normalizing
    /// sets it, so a section that held one is not the same as its normalized copy, and the copy is the one kept and written.
    /// </summary>
    internal static bool SameItems<T>( ImmutableArray<T> first, ImmutableArray<T> second ) =>
        first.IsDefault || second.IsDefault ? first.IsDefault && second.IsDefault : first.SequenceEqual( second );

    /// <summary>Adds whether the array is set, then each item, to a hash, so arrays <see cref="SameItems{T}" /> finds equal hash alike.</summary>
    internal static void AddItems<T>( ref HashCode hash, ImmutableArray<T> items )
    {
        hash.Add( items.IsDefault );
        foreach ( var item in items.IsDefault ? [] : items )
        {
            hash.Add( item );
        }
    }

    internal static float Clamp( float value, float min, float max, float fallback ) => Math.Clamp( float.IsFinite( value ) ? value : fallback, min, max );

    internal static string Text( string value, string fallback ) => string.IsNullOrWhiteSpace( value ) ? fallback : value.Trim( );

    internal static ImmutableArray<string> ItemIds( ImmutableArray<string> values ) => Kept( values, CleanItemIds( values ) );

    private static ImmutableArray<string> CleanItemIds( ImmutableArray<string> values ) => (values.IsDefault ? [] : values)
        .Where( value => !string.IsNullOrWhiteSpace( value ) && value.Length <= 80 )
        .Select( value => value.Trim( ) )
        .Distinct( StringComparer.Ordinal )
        .Take( 256 )
        .ToImmutableArray( );
}
