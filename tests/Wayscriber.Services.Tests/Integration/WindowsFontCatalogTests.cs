using SkiaSharp;
using Wayscriber.Config;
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
        Assert.Contains( catalog.Families, family => family.Monospace );
        Assert.All( catalog.Families, family =>
        {
            Assert.False( string.IsNullOrWhiteSpace( family.Name ) );
            Assert.False( family.Name.StartsWith( '@' ) );
        } );
    }

    [Fact]
    public void GuardChecksRejectNullLoaderAndFontManager( )
    {
        Assert.Throws<ArgumentNullException>( ( ) => SystemFontCatalog.SetWindowsLoader( null! ) );
        Assert.Throws<ArgumentNullException>( ( ) => WindowsFontCatalog.LoadFrom( null! ) );
    }
}
