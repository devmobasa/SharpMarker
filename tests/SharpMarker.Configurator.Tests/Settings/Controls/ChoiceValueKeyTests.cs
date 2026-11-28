using System.Collections;
using System.Reflection;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Every choice caption names a value some setting can hold, in both languages. The caption table is keyed by the value strings the
/// configuration file holds, so a value a setting no longer offers would otherwise keep a caption nothing shows.
/// </summary>
public sealed class ChoiceValueKeyTests
{
    [Fact]
    public void EveryChoiceCaptionNamesAValueASettingOffers( )
    {
        var offered = OfferedValues( );

        foreach ( var text in new ChoiceText[] { new EnglishChoiceText( ), new SimplifiedChineseChoiceText( ) } )
        {
            var stale = text.Values.Keys
                .Where( key => !offered.Contains( key ) )
                .Order( StringComparer.Ordinal )
                .ToArray( );

            Assert.True( stale.Length == 0, $"{text.GetType( ).Name}: captions for values no setting offers: {string.Join( ", ", stale )}" );
        }
    }

    /// <summary>The serialized tokens of every enum a setting holds, the colour names and the activation signals.</summary>
    private static HashSet<string> OfferedValues( )
    {
        var values = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var type in SettingEnums( typeof( AppConfig ), [] ) )
        {
            values.UnionWith( EnumChoices.SerializedTokens( type ) );
        }

        values.UnionWith( SettingsCatalog.ColorNames );
        values.UnionWith( ["SIGUSR1", "SIGUSR2"] );

        return values;
    }

    /// <summary>The enum types of the settings reachable from <paramref name="type"/>, through nested sections and collections.</summary>
    private static IEnumerable<Type> SettingEnums( Type type, HashSet<Type> seen )
    {
        if ( !seen.Add( type ) )
        {
            return [];
        }

        return type
            .GetProperties( BindingFlags.Public | BindingFlags.Instance )
            .SelectMany( property => Held( property.PropertyType ) )
            .SelectMany( held => EnumsOf( held, seen ) );
    }

    private static IEnumerable<Type> EnumsOf( Type held, HashSet<Type> seen )
    {
        if ( held.IsEnum )
        {
            return [held];
        }

        return held.Namespace?.StartsWith( "SharpMarker", StringComparison.Ordinal ) == true ? SettingEnums( held, seen ) : [];
    }

    /// <summary>The types a property holds, looking through nullable values and through the keys and elements of collections.</summary>
    private static IEnumerable<Type> Held( Type type )
    {
        var underlying = Nullable.GetUnderlyingType( type ) ?? type;
        if ( underlying == typeof( string ) || !typeof( IEnumerable ).IsAssignableFrom( underlying ) )
        {
            return [underlying];
        }

        Type[] elements = underlying.IsArray ? [underlying.GetElementType( )!] : underlying.GetGenericArguments( );

        return elements.SelectMany( Held );
    }
}
