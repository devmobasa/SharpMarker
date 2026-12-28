using SkiaSharp;
using Wayscriber.Services.Integration;

namespace Wayscriber.Services.Tests;

public sealed class WindowsFontCatalogTests
{
    [Fact]
    public void LoadFromEnumeratesInstalledFamiliesWithoutVerticalAliases( )
    {
        var catalog = WindowsFontCatalog.LoadFrom( SKFontManager.Default );

        Assert.Null( catalog.Error );
        Assert.True( catalog.Families.Length > 3 );
        Assert.All( catalog.Families, family =>
        {
            Assert.False( string.IsNullOrWhiteSpace( family.Name ) );
            Assert.False( family.Name.StartsWith( '@' ) );
        } );
    }
}
