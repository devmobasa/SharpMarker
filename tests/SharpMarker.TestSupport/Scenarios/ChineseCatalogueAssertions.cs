using System.Reflection;
using Xunit;

namespace SharpMarker.TestSupport;

/// <summary>Checks shipped bundles recursively, including nested areas that could otherwise silently retain English.</summary>
internal static class ChineseCatalogueAssertions
{
    internal static void AllAreasAreChinese( object bundle )
    {
        var areas = bundle
            .GetType( )
            .GetProperties( BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance )
            .Where( property => property.PropertyType.Name.EndsWith( "Text", StringComparison.Ordinal ) );
        foreach ( var property in areas )
        {
            var area = property.GetValue( bundle );
            Assert.NotNull( area );
            if ( property.PropertyType.IsAbstract )
            {
                Assert.StartsWith( "SimplifiedChinese", area.GetType( ).Name, StringComparison.Ordinal );
            }

            AllAreasAreChinese( area );
        }
    }
}
