using System.Collections;
using System.Reflection;
using SharpMarker.Config;
using SharpMarker.Services.Integration;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Every text table keyed by an enum names each of its members in both shipped languages. The tables are dictionaries, so a member a
/// later change adds compiles; without this check its text would be missing only on the path that shows it, as a KeyNotFoundException.
/// </summary>
public sealed class EnumTextCoverageTests
{
    /// <summary>Tables that name only some members on purpose, with the members they leave out.</summary>
    private static readonly Dictionary<string, object[]> Partial = new( StringComparer.Ordinal )
    {
        // A status result shows the service state's own text.
        [nameof( ConfiguratorText.Background ) + "." + nameof( BackgroundText.Results )] = [SetupResultKind.Status]
    };

    public static TheoryData<string> Languages => [UiLanguageNames.English, UiLanguageNames.SimplifiedChinese];

    [Theory]
    [MemberData( nameof( Languages ) )]
    public void EveryEnumKeyedTableNamesEveryMemberWithText( string language )
    {
        var text = ConfiguratorLanguages.Shipped.Resolve( language, new( ) );

        var tables = Tables( text, "", new HashSet<object>( ReferenceEqualityComparer.Instance ) ).ToArray( );

        Assert.Contains( tables, table => table.Path == nameof( ConfiguratorText.SavedSessions ) + "." + nameof( SavedSessionsText.Errors ) );
        foreach ( var (path, members, table) in tables )
        {
            var expected = members.Except( Partial.GetValueOrDefault( path ) ?? [] ).Order( ).ToArray( );
            var named = table.Keys.Cast<object>( ).Order( ).ToArray( );

            Assert.True( expected.SequenceEqual( named ), $"{language} {path}: expected {string.Join( ", ", expected )}; has {string.Join( ", ", named )}" );
            Assert.All( table.Values.Cast<string>( ), value => Assert.False( string.IsNullOrWhiteSpace( value ), $"{language} {path}" ) );
        }
    }

    /// <summary>Each enum-keyed table among the text areas reachable from <paramref name="area"/>, by its property path.</summary>
    private static IEnumerable<(string Path, object[] Members, IDictionary Table)> Tables( object area, string path, HashSet<object> seen )
    {
        if ( !seen.Add( area ) )
        {
            yield break;
        }

        foreach ( var property in area
                     .GetType( )
                     .GetProperties( BindingFlags.Public | BindingFlags.Instance )
                     .Where( property => property.GetIndexParameters( ).Length == 0 ) )
        {
            var value = property.GetValue( area );
            var name = path.Length == 0 ? property.Name : path + "." + property.Name;
            if ( EnumKey( property.PropertyType ) is { } key )
            {
                yield return (name, Enum.GetValues( key ).Cast<object>( ).ToArray( ), Assert.IsAssignableFrom<IDictionary>( value ));
            }
            else if ( value is not null && IsTextArea( property.PropertyType ) )
            {
                foreach ( var found in Tables( value, name, seen ) )
                {
                    yield return found;
                }
            }
        }
    }

    /// <summary>The enum a dictionary of text is keyed by, or none for any other property.</summary>
    private static Type? EnumKey( Type type ) => type
        .GetInterfaces( )
        .Append( type )
        .Where( candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition( ) == typeof( IReadOnlyDictionary<,> ) )
        .Select( candidate => candidate.GetGenericArguments( ) )
        .Where( arguments => arguments[0].IsEnum && arguments[1] == typeof( string ) )
        .Select( arguments => arguments[0] )
        .FirstOrDefault( );

    private static bool IsTextArea( Type type ) => type is { IsClass: true } && type != typeof( string ) && type.Namespace?.StartsWith( "SharpMarker" ) == true;
}
