using System.Collections;
using System.Reflection;

namespace SharpMarker.Architecture.Tests;

public sealed partial class SimplifiedChineseGlossaryTests
{
    // Tables that deliberately omit enum values, with their reason.
    private static readonly HashSet<(string Type, string Member)> IncompleteEnumTables =
    [
        // OperationText.BusyLabels leaves out slots that may run concurrently.
        (typeof( OperationText ).FullName!, nameof( OperationText.BusyLabels )),
        // TourText.BodyCaptions holds only the fixed step texts; DrawAndUndo, ColourAndSize and HideAndComeBack compose theirs from keys.
        (typeof( TourText ).FullName!, nameof( TourText.BodyCaptions )),
        // SessionFailureText.StorageCauses covers only storage causes that have a sentence of their own; Other and TooLarge fall back.
        ("SharpMarker.App.SessionFailureText", "StorageCauses"),
        // BackgroundText.Results intentionally omits SetupResultKind.Status, which is shown via status fields rather than Result().
        ("SharpMarker.Configurator.BackgroundText", "Results")
    ];

    [Fact]
    public void EnumKeyedTablesCoverEveryEnumValueInBothLanguages( )
    {
        var checkedCount = 0;
        var failures = new List<string>( );
        foreach ( var area in TranslatedAreas( ) )
        {
            checkedCount += VerifyEnumTables( area, failures );
        }

        Assert.True( checkedCount > 0, "Expected at least one enum-keyed text table." );
        Assert.True( failures.Count == 0, string.Join( Environment.NewLine, failures ) );
    }

    private static int VerifyEnumTables( TextArea area, List<string> failures )
    {
        var count = 0;
        var properties = area.Contract
            .GetProperties( LocalNames.InstanceMembers )
            .Where( property => property.GetIndexParameters( ).Length == 0 );

        foreach ( var property in properties )
        {
            var keyType = EnumDictionaryKeyType( property.PropertyType );
            if ( keyType is null )
            {
                continue;
            }

            if ( IncompleteEnumTables.Contains( (area.Contract.FullName!, property.Name) ) )
            {
                continue;
            }

            CheckAllEnumKeys( area.Contract, property, keyType, area.English, "English", failures );
            CheckAllEnumKeys( area.Contract, property, keyType, area.Chinese!, "SimplifiedChinese", failures );
            count++;
        }

        return count;
    }

    private static Type? EnumDictionaryKeyType( Type propertyType )
    {
        var candidates = propertyType.GetInterfaces( ).Prepend( propertyType );
        foreach ( var candidate in candidates )
        {
            if ( candidate.IsGenericType && candidate.GetGenericTypeDefinition( ) == typeof( IReadOnlyDictionary<,> ) )
            {
                var keyType = candidate.GetGenericArguments( )[0];

                return keyType.IsEnum ? keyType : null;
            }
        }

        return null;
    }

    private static void CheckAllEnumKeys( Type contract, PropertyInfo property, Type keyType, object instance, string language, List<string> failures )
    {
        var value = property.GetValue( instance );
        Assert.NotNull( value );

        var entries = Assert.IsAssignableFrom<IEnumerable>( value );
        var actual = new HashSet<object>( );
        foreach ( var entry in entries )
        {
            actual.Add( EntryKey( entry ) );
        }

        var expected = Enum.GetValues( keyType ).Cast<object>( ).ToHashSet( );
        if ( !expected.SetEquals( actual ) )
        {
            failures.Add( $"{language} {contract.FullName}.{property.Name} does not match every {keyType.Name} value. " +
                          $"Missing: {string.Join( ", ", expected.Except( actual ) )}; Extra: {string.Join( ", ", actual.Except( expected ) )}." );
        }
    }
}
