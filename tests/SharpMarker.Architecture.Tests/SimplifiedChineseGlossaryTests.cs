using System.Collections;
using System.Collections.Immutable;
using System.Reflection;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Architecture.Tests;

public sealed partial class SimplifiedChineseGlossaryTests
{
    [Fact]
    public void ShippedChineseAreasUseRequiredGlossaryTerms( )
    {
        foreach ( var assemblyName in LocalNames.Assemblies )
        {
            var assembly = Assembly.Load( assemblyName );
            var areas = assembly
                .GetTypes( )
                .Where( IsChineseArea );
            foreach ( var area in areas )
            {
                var contract = area.BaseType!;
                var englishName = area.FullName!.Replace( LocalNames.ChinesePrefix, LocalNames.EnglishPrefix, StringComparison.Ordinal );
                var englishType = assembly.GetType( englishName, throwOnError: true )!;
                Assert.Equal( contract, englishType.BaseType );
                CompareArea( contract, Create( englishType ), Create( area ) );
            }
        }
    }

    [Theory]
    [InlineData( "Open command palette", "打开命令面板", 0 )]
    [InlineData( "Open command palette", "打开调色板", 1 )]
    [InlineData( "Clipboard and toolbar", "剪贴板与工具栏", 0 )]
    [InlineData( "Clipboard and toolbar", "工具栏", 1 )]
    [InlineData( "interface language…", "界面语言…", 0 )]
    [InlineData( "toolkit and image", "", 1 )]
    [InlineData( "toolkit and images", "", 0 )]
    [InlineData( "Active output", "当前输出", 0 )]
    [InlineData( "Active output", "活动输出", 1 )]
    public void ExactTermsRejectWrongWordingWithoutMatchingInsideWords( string english, string chinese, int missing )
    {
        Assert.Equal( missing, RequiredGlossaryTerms.Missing( "Control.Caption", english, chinese ).Count( ) );
    }

    [Fact]
    public void TypedAreaComparisonAcceptsTermsAndRejectsEnglishFallback( )
    {
        var english = new EnglishFontPickerText( );
        var translated = new EnglishFontPickerText( value => value
            .Replace( "font picker", "字体选择器", StringComparison.OrdinalIgnoreCase )
            .Replace( "Monospace", "等宽字体", StringComparison.Ordinal ) );
        CompareArea( typeof( FontPickerText ), english, translated );

        var failure = Assert.Throws<Xunit.Sdk.TrueException>( ( ) => CompareArea( typeof( FontPickerText ), english, english ) );
        Assert.Contains( "字体选择器", failure.Message, StringComparison.Ordinal );
    }

    [Fact]
    public void KeyedChoiceCaptionsAreCheckedWhileControlIdsStayVerbatim( )
    {
        var english = new Dictionary<int, PropertyChoice> { [1] = new( "blackout", "Black out", ControlId: "Black out" ) };
        var chinese = new Dictionary<int, PropertyChoice> { [1] = new( "blackout", "涂黑", ControlId: "Black out" ) };
        CompareValue( "Choices", english, chinese );

        var failure = Assert.Throws<Xunit.Sdk.TrueException>( ( ) => CompareValue( "Choices", english, english ) );
        Assert.Contains( "涂黑", failure.Message, StringComparison.Ordinal );
    }

    private static bool IsChineseArea( Type type ) => IsTextArea( type, LocalNames.ChinesePrefix );

    private static bool IsTextArea( Type type, string prefix )
    {
        if ( type is not { IsClass: true, IsAbstract: false, BaseType.IsAbstract: true } )
        {
            return false;
        }

        return type.Name.StartsWith( prefix, StringComparison.Ordinal ) &&
               type.BaseType.Name.EndsWith( LocalNames.TextSuffix, StringComparison.Ordinal );
    }

    private static object Create( Type type )
    {
        var constructor = Assert.Single( type.GetConstructors( LocalNames.InstanceMembers ), HasSupportedParameters );
        var arguments = constructor
            .GetParameters( )
            .Select( parameter => parameter.IsOptional ? parameter.DefaultValue : Samples( parameter.ParameterType, type )[0] )
            .ToArray( );

        return constructor.Invoke( arguments );
    }

    private static bool HasSupportedParameters( ConstructorInfo constructor ) => constructor
        .GetParameters( )
        .All( parameter => parameter.IsOptional || IsTextContract( parameter.ParameterType ) );

    private static bool IsTextContract( Type type ) => type.IsAbstract && type.Name.EndsWith( LocalNames.TextSuffix, StringComparison.Ordinal );

    private static void CompareArea( Type contract, object english, object chinese, Action<string, string, string>? visit = null )
    {
        var source = AreaValues( contract, english ).ToArray( );
        var target = AreaValues( contract, chinese ).ToArray( );
        Assert.Equal( source.Length, target.Length );
        for ( var index = 0; index < source.Length; index++ )
        {
            Assert.Equal( source[index].Member, target[index].Member );
            CompareValue( source[index].Member, source[index].Value, target[index].Value, visit );
        }
    }

    private static void CompareValue( string member, object? english, object? chinese, Action<string, string, string>? visit = null )
    {
        if ( english is string source )
        {
            var translated = Assert.IsType<string>( chinese );
            visit?.Invoke( member, source, translated );
            var missing = RequiredGlossaryTerms
                .Missing( member, source, translated )
                .ToArray( );
            Assert.True( missing.Length == 0, $"{member}: {source} → {translated}; missing {string.Join( ", ", missing.Select( pair => pair.Chinese ) )}" );

            return;
        }

        if ( english is IEnumerable entries )
        {
            CompareEntries( member, entries, Assert.IsAssignableFrom<IEnumerable>( chinese ), visit );

            return;
        }

        if ( english is null || english.GetType( ).IsPrimitive || english.GetType( ).IsEnum )
        {
            return;
        }

        Assert.NotNull( chinese );
        var valueType = english.GetType( );
        if ( IsTextArea( valueType, LocalNames.EnglishPrefix ) )
        {
            // Nested areas have different implementation types but share the same abstract display contract.
            CompareArea( valueType.BaseType!, english, chinese, visit );

            return;
        }

        var properties = english
            .GetType( )
            .GetProperties( LocalNames.InstanceMembers )
            .Where( IsDisplayProperty );

        foreach ( var property in properties )
        {
            CompareValue( member + "." + property.Name, property.GetValue( english ), property.GetValue( chinese ), visit );
        }

        // Named tuple captions are public fields at runtime. Item1 in LayoutSections is a stable token, not display text.
        var fields = english
            .GetType( )
            .GetFields( BindingFlags.Instance | BindingFlags.Public )
            .Where( field => field.FieldType == typeof( string ) );

        foreach ( var field in fields )
        {
            if ( field.Name == LocalNames.TupleFirst && member.StartsWith( LocalNames.LayoutSections, StringComparison.Ordinal ) )
            {
                continue;
            }

            CompareValue( member + "." + field.Name, field.GetValue( english ), field.GetValue( chinese ), visit );
        }
    }

    private static bool IsDisplayProperty( PropertyInfo property ) =>
        (property.PropertyType == typeof( string ) || typeof( IEnumerable ).IsAssignableFrom( property.PropertyType )) &&
        !LocalNames.PreservedMembers.Contains( (property.DeclaringType!.Name, property.Name) );

    private static void CompareEntries( string member, IEnumerable english, IEnumerable chinese, Action<string, string, string>? visit )
    {
        var source = english
            .Cast<object>( )
            .ToArray( );

        var target = chinese
            .Cast<object>( )
            .ToArray( );
        if ( source.Length == 0 || source[0].GetType( ).GetProperty( LocalNames.KeyProperty ) is null )
        {
            Assert.Equal( source.Length, target.Length );
            for ( var index = 0; index < source.Length; index++ )
            {
                CompareValue( member + "[" + index + "]", source[index], target[index], visit );
            }

            return;
        }

        var translated = target.ToDictionary( EntryKey, EntryValue );
        foreach ( var entry in source )
        {
            var key = EntryKey( entry );
            Assert.True( translated.TryGetValue( key, out var value ), $"{member}: missing key {key}" );
            CompareValue( member + "[" + key + "]", EntryValue( entry ), value, visit );
        }
    }

    private static object EntryKey( object entry )
    {
        var property = entry.GetType( ).GetProperty( LocalNames.KeyProperty );
        Assert.NotNull( property );
        var key = property.GetValue( entry );
        Assert.NotNull( key );

        return key;
    }

    private static object? EntryValue( object entry ) => entry.GetType( ).GetProperty( LocalNames.ValueProperty )!.GetValue( entry );

    private static IEnumerable<object?[]> Arguments( MethodInfo method, Type area )
    {
        var samples = method
            .GetParameters( )
            .Select( parameter => Samples( parameter.ParameterType, area ) )
            .ToArray( );

        var baseline = samples
            .Select( values => values[0] )
            .ToArray( );
        yield return baseline;

        // Vary one argument at a time: covers plural, Boolean, enum and nullable branches without a Cartesian explosion.
        for ( var index = 0; index < samples.Length; index++ )
        {
            foreach ( var value in samples[index].Skip( 1 ) )
            {
                var arguments = ( object?[] ) baseline.Clone( );
                arguments[index] = value;

                yield return arguments;
            }
        }
    }

    private static object?[] Samples( Type type, Type area )
    {
        var underlying = Nullable.GetUnderlyingType( type );
        if ( underlying is not null )
        {
            return [.. Samples( underlying, area ), null];
        }

        if ( type.IsEnum )
        {
            return Enum.GetValues( type )
                .Cast<object?>( )
                .ToArray( );
        }

        if ( type == typeof( ConfigIssue ) )
        {
            return Enum.GetValues<SettingsError>( )
                .Select( error => ( object? ) new ConfigIssue( LocalNames.Argument, error, LocalNames.Argument ) )
                .ToArray( );
        }

        if ( type == typeof( CommandText ) )
        {
            // Command labels are supplied arguments, not words translated by the receiving area's message template.
            return [new EnglishCommandText( _ => LocalNames.Argument )];
        }

        if ( type.IsAbstract && type.Name.EndsWith( LocalNames.TextSuffix, StringComparison.Ordinal ) )
        {
            var prefix = IsChineseArea( area ) ? LocalNames.ChinesePrefix : LocalNames.EnglishPrefix;
            var implementation = type.Assembly.GetType( type.Namespace + "." + prefix + type.Name );
            if ( implementation is null )
            {
                // Parallel translation batches pass English for dependencies owned by a different area.
                implementation = type.Assembly.GetType( type.Namespace + "." + LocalNames.EnglishPrefix + type.Name, throwOnError: true )!;
            }

            return [Create( implementation )];
        }

        return Type.GetTypeCode( type ) switch
        {
            TypeCode.String => [LocalNames.Argument],
            TypeCode.Boolean => [false, true],
            TypeCode.Int32 => [1, 2],
            TypeCode.UInt32 => [1u, 2u],
            TypeCode.Int64 => [1L, 2L],
            TypeCode.Single => [1f, 2f],
            TypeCode.Double => [1d, 2d],
            _ => OtherSamples( type )
        };
    }

    private static object?[] OtherSamples( Type type )
    {
        if ( type == typeof( DateTimeOffset ) )
        {
            return [SampleLocalDate];
        }

        if ( type == typeof( IEnumerable<string> ) )
        {
            return [Array.Empty<string>( ), new[] { LocalNames.Argument }];
        }

        if ( type == typeof( ImmutableArray<string> ) )
        {
            return [ImmutableArray<string>.Empty, ImmutableArray.Create( LocalNames.Argument )];
        }

        return StructuredSamples( type );
    }

    private static class LocalNames
    {
        internal const string ChinesePrefix = "SimplifiedChinese";

        internal const string EnglishPrefix = "English";

        internal const string TextSuffix = "Text";

        internal const string KeyProperty = "Key";

        internal const string ValueProperty = "Value";

        internal const string Argument = "__glossary_argument__";

        internal const string TupleFirst = "Item1";

        internal const string LayoutSections = "SharpMarker.Interaction.Localization.PopupText.LayoutSections[";

        internal const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // Stable drawing values, automation ids, icon tokens and command names are deliberately outside translation.
        internal static readonly (string Type, string Member)[] PreservedMembers =
        [
            ("PropertyChoice", "Value"), ("PropertyChoice", "ControlId"), ("PropertyChoice", "Id"),
            ("RadialSlice", "Icon"), ("RadialSlice", "Command"), ("TourTask", "Command")
        ];

        internal static readonly string[] Assemblies =
        [
            "SharpMarker.Config", "SharpMarker.Domain", "SharpMarker.Interaction", "SharpMarker.App",
            "SharpMarker.Services", "SharpMarker.Platform.Wayland", "SharpMarker.Configurator"
        ];
    }
}
