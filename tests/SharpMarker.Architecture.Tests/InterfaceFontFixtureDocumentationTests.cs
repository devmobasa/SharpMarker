namespace SharpMarker.Architecture.Tests;

public sealed class InterfaceFontFixtureDocumentationTests
{
    [Theory]
    [InlineData( "THIRD-PARTY-NOTICES.md" )]
    public void CatalogueFontAttributionLinksToItsFullCatalogueReadme( string document )
    {
        var root = ProjectModel.RepositoryRoot( );
        var path = Path.Combine( root, LocalNames.Readme );
        Assert.True( File.Exists( path ), path );

        var markdown = File.ReadAllText( Path.Combine( root, document ) );
        var relative = Path.GetRelativePath( Path.GetDirectoryName( Path.Combine( root, document ) )!, path );
        Assert.Contains( "](" + relative + ")", markdown, StringComparison.Ordinal );
    }

    private static class LocalNames
    {
        internal const string Readme = "tests/SharpMarker.TestSupport/Fixtures/InterfaceLanguages/README.md";
    }
}
