using System.Reflection;
using SharpMarker.Config;

namespace SharpMarker.Architecture.Tests;

/// <summary>The search for the shipped text areas. Every check of this class takes its areas from here.</summary>
public sealed partial class SimplifiedChineseGlossaryTests
{
    [Fact]
    public void TheSearchFindsExactlyTheAreasThatTheInterfaceTextHolds( )
    {
        var assembly = typeof( UiText ).Assembly;
        var held = new HashSet<Type>( );
        CollectHeldTexts( typeof( UiText ), held );

        var expected = held
            .Where( type => type.Assembly == assembly )
            .Select( type => type.FullName )
            .Order( StringComparer.Ordinal );

        var found = AreaContracts( assembly )
            .Select( type => type.FullName )
            .Order( StringComparer.Ordinal );

        Assert.Equal( expected, found );
    }

    /// <summary>Goes by the names of the property types alone, so that the search is compared with something it does not decide.</summary>
    private static void CollectHeldTexts( Type owner, HashSet<Type> held )
    {
        var texts = owner
            .GetProperties( BindingFlags.Instance | BindingFlags.Public )
            .Select( property => property.PropertyType )
            .Where( type => type.Name.EndsWith( LocalNames.TextSuffix, StringComparison.Ordinal ) );

        foreach ( var text in texts )
        {
            if ( held.Add( text ) )
            {
                CollectHeldTexts( text, held );
            }
        }
    }

    /// <summary>
    /// A text area in both languages. Its contract is the abstract base of its two language classes, or the class itself when one class has
    /// a static instance for each language.
    /// </summary>
    private sealed record TextArea( Type Contract, object English, object? Chinese );

    private static IEnumerable<TextArea> TranslatedAreas( )
    {
        var contracts = LocalNames.Assemblies
            .Select( Assembly.Load )
            .SelectMany( AreaContracts );

        foreach ( var contract in contracts )
        {
            if ( contract == typeof( InterfaceFontNoticeText ) )
            {
                // Missing CJK glyphs require English-only recovery guidance; no Chinese counterpart exists.
                continue;
            }

            var area = AreaOf( contract );
            Assert.True( area.Chinese is not null, $"{contract.FullName} has no Chinese text" );

            yield return area;
        }
    }

    private static IEnumerable<Type> AreaContracts( Assembly assembly ) => assembly
        .GetTypes( )
        .Select( ContractOf )
        .OfType<Type>( )
        .Distinct( );

    private static Type? ContractOf( Type type )
    {
        if ( IsSingleClassArea( type ) )
        {
            return type;
        }

        return IsTextArea( type, LocalNames.EnglishPrefix ) || IsChineseArea( type ) ? type.BaseType : null;
    }

    private static TextArea NamedArea( string assemblyName, string contractName ) =>
        AreaOf( Assembly.Load( assemblyName ).GetType( contractName, throwOnError: true )! );

    private static TextArea AreaOf( Type contract )
    {
        if ( IsSingleClassArea( contract ) )
        {
            return new( contract, LanguageInstance( contract, LocalNames.EnglishPrefix )!, LanguageInstance( contract, LocalNames.ChinesePrefix ) );
        }

        var english = LanguageClass( contract, LocalNames.EnglishPrefix );
        var chinese = LanguageClass( contract, LocalNames.ChinesePrefix );
        Assert.True( english is not null, $"{contract.FullName} has no English text" );

        return new( contract, Create( english ), chinese is null ? null : Create( chinese ) );
    }

    private static Type? LanguageClass( Type contract, string prefix )
    {
        var type = contract.Assembly.GetType( contract.Namespace + "." + prefix + contract.Name );
        Assert.True( type is null || type.BaseType == contract, $"{type?.FullName} does not implement {contract.FullName}" );

        return type;
    }

    private static bool IsSingleClassArea( Type type )
    {
        if ( type is not { IsClass: true, IsAbstract: false } || LocalNames.Bundles.Contains( type.Name ) )
        {
            return false;
        }

        return type.Name.EndsWith( LocalNames.TextSuffix, StringComparison.Ordinal ) &&
               type.GetProperty( LocalNames.EnglishPrefix, LocalNames.StaticMembers )?.PropertyType == type;
    }

    private static object? LanguageInstance( Type area, string language ) => area
        .GetProperty( language, LocalNames.StaticMembers )
        ?.GetValue( null );

    private static bool IsChinese( object area )
    {
        var type = area.GetType( );

        return IsChineseArea( type ) || IsSingleClassArea( type ) && ReferenceEquals( area, LanguageInstance( type, LocalNames.ChinesePrefix ) );
    }

    private static bool IsTextContract( Type type ) =>
        type.IsAbstract && type.Name.EndsWith( LocalNames.TextSuffix, StringComparison.Ordinal ) || IsSingleClassArea( type );

    /// <summary>
    /// A pattern of a single-class area, which the area's own methods fill in. The comparisons read those methods and leave the pattern out,
    /// and the font check reads the pattern as well.
    /// </summary>
    private static bool IsPattern( PropertyInfo property ) =>
        property.Name.EndsWith( LocalNames.PatternSuffix, StringComparison.Ordinal ) && IsSingleClassArea( property.DeclaringType! );
}
