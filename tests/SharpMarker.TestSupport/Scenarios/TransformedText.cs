using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;

namespace SharpMarker.TestSupport;

/// <summary>Copies of a text class that has one instance for each language, for the test locale and the wording tests.</summary>
internal static class TransformedText
{
    private static readonly HashSet<(string Type, string Property)> PreservedProperties =
    [
        (typeof( SessionsText ).FullName!, nameof( SessionsText.SavedDatePattern )),
        (typeof( CommandPanelText ).FullName!, nameof( CommandPanelText.CommandListSeparator )),
        ("SharpMarker.Configurator.EditorText", "ExamplePage"),
        ("SharpMarker.Configurator.EditorText", "LowercaseDragButton"),
        ("SharpMarker.Configurator.ControlsText", "LowercaseLabel")
    ];

    private static readonly HashSet<(string Type, string Property)> PreservedFirstElements =
    [
        (typeof( PopupText ).FullName!, nameof( PopupText.LayoutSections ))
    ];

    private static readonly HashSet<(string Type, string Property)> PreservedSecondElements =
    [
        (typeof( ChromeMenuText ).FullName!, nameof( ChromeMenuText.ReplayKeys ))
    ];

    internal static bool IsPreserved( Type area, string property ) => PreservedProperties.Contains( (area.FullName!, property) );

    /// <summary>
    /// A copy of <paramref name="area"/> with every text passed through <paramref name="transform"/> once. Another type of property needs a
    /// case of its own here, so that its texts are never left as they are.
    /// </summary>
    internal static T Of<T>( T area, Func<string, string> transform ) where T : class
    {
        var copy = Activator.CreateInstance<T>( );
        var properties = typeof( T )
            .GetProperties( BindingFlags.Public | BindingFlags.Instance )
            .Where( property => property.CanWrite );

        foreach ( var property in properties )
        {
            var value = property.GetValue( area );
            if ( IsPreserved( typeof( T ), property.Name ) )
            {
                property.SetValue( copy, value );

                continue;
            }

            if ( value is string text )
            {
                property.SetValue( copy, transform( text ) );

                continue;
            }

            if ( value is ImmutableArray<string> items )
            {
                property.SetValue( copy, TransformStrings( items, transform ) );

                continue;
            }

            if ( value is IReadOnlyList<string> list )
            {
                property.SetValue( copy, TransformReadOnlyList( list, transform ) );

                continue;
            }

            if ( value is ImmutableArray<(string First, string Second)> pairs )
            {
                var key = (typeof( T ).FullName!, property.Name);
                var preserveFirst = PreservedFirstElements.Contains( key );
                var preserveSecond = PreservedSecondElements.Contains( key );
                property.SetValue( copy, TransformPairs( pairs, preserveFirst, preserveSecond, transform ) );

                continue;
            }

            if ( value is not null && TryTransformDictionary( property.PropertyType, value, transform, out var dictionary ) )
            {
                property.SetValue( copy, dictionary );

                continue;
            }

            if ( value is not null && TryTransformNestedText( value, transform, out var nested ) )
            {
                property.SetValue( copy, nested );

                continue;
            }

            throw new NotSupportedException( $"{typeof( T ).Name}.{property.Name} is not a string, so it cannot be transformed." );
        }

        return copy;
    }

    private static ImmutableArray<string> TransformStrings( ImmutableArray<string> items, Func<string, string> transform )
    {
        var builder = ImmutableArray.CreateBuilder<string>( items.Length );
        foreach ( var item in items )
        {
            builder.Add( transform( item ) );
        }

        return builder.MoveToImmutable( );
    }

    private static IReadOnlyList<string> TransformReadOnlyList( IReadOnlyList<string> items, Func<string, string> transform )
    {
        var copy = new string[items.Count];
        for ( var index = 0; index < items.Count; index++ )
        {
            copy[index] = transform( items[index] );
        }

        return Array.AsReadOnly( copy );
    }

    private static ImmutableArray<(string, string)> TransformPairs( ImmutableArray<(string First, string Second)> pairs, bool preserveFirst,
        bool preserveSecond, Func<string, string> transform )
    {
        var builder = ImmutableArray.CreateBuilder<(string, string)>( pairs.Length );
        foreach ( var (first, second) in pairs )
        {
            builder.Add( (preserveFirst ? first : transform( first ), preserveSecond ? second : transform( second )) );
        }

        return builder.MoveToImmutable( );
    }

    private static bool TryTransformNestedText( object value, Func<string, string> transform, out object transformed )
    {
        var type = value.GetType( );
        if ( !type.Name.EndsWith( "Text", StringComparison.Ordinal ) || type is not { IsClass: true, IsAbstract: false } )
        {
            transformed = null!;

            return false;
        }

        if ( type.GetProperty( "English", BindingFlags.Static | BindingFlags.Public )?.PropertyType == type )
        {
            var method = typeof( TransformedText )
                .GetMethod( nameof( Of ), BindingFlags.NonPublic | BindingFlags.Static )!
                .MakeGenericMethod( type );

            transformed = method.Invoke( null, [value, transform] )!;

            return true;
        }

        var constructors = type.GetConstructors( BindingFlags.Public | BindingFlags.Instance );
        if ( constructors.Length != 1 )
        {
            transformed = null!;

            return false;
        }

        var parameters = constructors[0].GetParameters( );
        if ( type.BaseType?.IsAbstract == true &&
             parameters.Length == 1 &&
             parameters[0].IsOptional &&
             parameters[0].ParameterType == typeof( Func<string, string> ) )
        {
            transformed = constructors[0].Invoke( [transform] );

            return true;
        }

        if ( parameters.Length > 0 && parameters.All( parameter => parameter.ParameterType == typeof( string ) ) )
        {
            var arguments = new object?[parameters.Length];
            for ( var index = 0; index < parameters.Length; index++ )
            {
                var name = parameters[index].Name;
                var property = name is null ? null : type.GetProperty( name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase );
                if ( property is null || !property.CanRead || property.GetValue( value ) is not string text )
                {
                    transformed = null!;

                    return false;
                }

                arguments[index] = transform( text );
            }

            transformed = constructors[0].Invoke( arguments );

            return true;
        }

        transformed = null!;

        return false;
    }

    private static bool TryTransformDictionary( Type propertyType, object value, Func<string, string> transform, out object transformed )
    {
        var dictionaryInterface = value
            .GetType( )
            .GetInterfaces( )
            .FirstOrDefault( iface => iface.IsGenericType && iface.GetGenericTypeDefinition( ) == typeof( IReadOnlyDictionary<,> ) &&
                                      iface.GetGenericArguments( )[1] == typeof( string ) );
        if ( dictionaryInterface is null )
        {
            transformed = null!;

            return false;
        }

        var keyType = dictionaryInterface.GetGenericArguments( )[0];
        var freeze = IsFrozenDictionary( propertyType ) || IsFrozenDictionary( value.GetType( ) );
        var method = typeof( TransformedText )
            .GetMethod( nameof( TransformDictionary ), BindingFlags.NonPublic | BindingFlags.Static )!
            .MakeGenericMethod( keyType );

        transformed = method.Invoke( null, [value, freeze, transform] )!;

        return true;
    }

    private static bool IsFrozenDictionary( Type type ) =>
        type.IsGenericType && type.GetGenericTypeDefinition( ) == typeof( FrozenDictionary<,> );

    private static object TransformDictionary<TKey>( IReadOnlyDictionary<TKey, string> source, bool freeze, Func<string, string> transform )
        where TKey : notnull
    {
        var copy = new Dictionary<TKey, string>( source.Count );
        foreach ( var (key, text) in source )
        {
            copy[key] = transform( text );
        }

        return freeze ? copy.ToFrozenDictionary( ) : copy;
    }
}
