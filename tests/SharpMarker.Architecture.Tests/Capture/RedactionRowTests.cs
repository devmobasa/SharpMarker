using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SharpMarker.Architecture.Tests;

/// <summary>Every worker that renders a page has its row in a redaction output table, as <see cref="RedactionRowRules"/> reads them.</summary>
public sealed class RedactionRowTests
{
    private const string TableFiles = "RedactionOutputTests*.cs";

    private const string ServicesDirectory = "/services";

    private const string WorkerFile = ServicesDirectory + "/Capture/PosterService.cs";

    private const string RendererDeclarations =
        "namespace SharpMarker.Rendering { " +
        "static class DocumentRaster { public static int Render() => 0; public static int RenderOverDesktop() => 0; } " +
        "static class DocumentPdf { public static int Render() => 0; } static class DocumentSvg { public static int Render() => 0; } } ";

    private const string DesktopWorker = "class PosterService { int Save() => SharpMarker.Rendering.DocumentRaster.RenderOverDesktop(); }";

    private const string PageWorker = "class PosterService { int Save() => SharpMarker.Rendering.DocumentRaster.Render(); }";

    private const string PdfWorker = "class PosterService { int Save() => SharpMarker.Rendering.DocumentPdf.Render(); }";

    private const string NoRows = "";

    [Fact]
    public void EveryWorkerThatRendersAPageHasARedactionRow( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var services = ProjectModel.Load( root, "Services" );

        var workers = RedactionRowRules.Workers( services, ProjectModel.ProjectDirectory( root, "Services" ) );
        var missing = RedactionRowRules.Missing( workers, TableTrees( root, "SharpMarker.Services.Tests" ), TableTrees( root, "SharpMarker.Rendering.Tests" ) );

        Assert.NotEmpty( workers );
        Assert.True( missing.Length == 0, string.Join( Environment.NewLine, missing ) );
    }

    [Fact]
    public void AWorkerWithoutARowIsNamedWithWhatToDo( )
    {
        var missing = Assert.Single( Missing( DesktopWorker, Table( NoRows ), Table( NoRows ) ) );

        Assert.Contains( "PosterService", missing, StringComparison.Ordinal );
        Assert.Contains( "DocumentRaster.RenderOverDesktop", missing, StringComparison.Ordinal );
        Assert.EndsWith( "Add a row to RedactionOutputTests in SharpMarker.Services.Tests.", missing, StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( "/* [Poster] = page => new PosterService().Save() */", "" )]
    [InlineData( "[Poster] = page => Read(\"PosterService\")", "" )]
    [InlineData( "[Poster] = Poster", "/// <summary>Runs <see cref=\"PosterService\"/>.</summary>\n int Poster(int page) => page;" )]
    public void AWorkerNamedOnlyInACommentOrInTextHasNoRow( string rows, string members ) =>
        Assert.Single( Missing( DesktopWorker, Table( rows, members ), Table( NoRows ) ) );

    [Theory]
    [InlineData( "using R = SharpMarker.Rendering.DocumentRaster; ", "class PosterService { int Save() => R.RenderOverDesktop(); }" )]
    [InlineData( "using static SharpMarker.Rendering.DocumentRaster; ", "class PosterService { int Save() => RenderOverDesktop(); }" )]
    [InlineData( "", "class PosterService { System.Func<int> Save = SharpMarker.Rendering.DocumentRaster.RenderOverDesktop; }" )]
    [InlineData( "", "class PosterService { class Step { int Save() => SharpMarker.Rendering.DocumentRaster.RenderOverDesktop(); } }" )]
    public void AWorkerIsFoundHoweverItReachesTheRenderer( string import, string worker )
    {
        var found = Assert.Single( Workers( import + RendererDeclarations + worker, WorkerFile ) );

        Assert.Equal( "PosterService", found.Name );
        Assert.Equal( ["DocumentRaster.RenderOverDesktop"], found.Methods );
    }

    [Theory]
    [InlineData( "[Poster] = page => new PosterService().Save()", "" )]
    [InlineData( "[Poster] = Poster", "int Poster(int page) => new PosterService().Save();" )]
    [InlineData( "[Poster] = page => Poster(page)", "int Poster(int page) { return Saved(); } int Saved() => new PosterService().Save();" )]
    public void ARowCoversAWorkerItNamesItselfOrThroughItsHelpers( string rows, string members ) =>
        Assert.Empty( Missing( DesktopWorker, Table( rows, members ), Table( NoRows ) ) );

    [Theory]
    [InlineData( "" )]
    [InlineData( "[Other] = page => page.Poster()" )]
    public void AHelperThatNoRowCallsCoversNoWorker( string rows )
    {
        const string helper = "int Poster(int page) => new PosterService().Save(); [Fact] void Test() => Poster(1);";

        Assert.Single( Missing( DesktopWorker, Table( rows, helper ), Table( NoRows ) ) );
    }

    [Fact]
    public void ARowInTheTableOfTextsCoversAWorker( )
    {
        const string table = "class RedactionOutputTests { object Outputs = new Rows { }; " +
                             "object Texts = new Rows { [Poster] = page => new PosterService().Save() }; }";

        Assert.Empty( Missing( DesktopWorker, table, Table( NoRows ) ) );
    }

    [Theory]
    [InlineData( "class RedactionOutputTests { object Outputs = new Rows { }; }", "Texts" )]
    [InlineData( "class RedactionOutputTests { object Outputs; object Texts = new Rows { }; }", "Outputs" )]
    [InlineData( "class OtherTests { object Outputs = new Rows { }; object Texts = new Rows { }; }", "Outputs" )]
    public void ATableThatIsNotFoundFailsWithItsName( string servicesTable, string table )
    {
        var error = Assert.Throws<InvalidOperationException>( ( ) => Missing( DesktopWorker, servicesTable, Table( NoRows ) ) );

        Assert.StartsWith( $"RedactionOutputTests in SharpMarker.Services.Tests has no field {table} ", error.Message, StringComparison.Ordinal );
    }

    [Fact]
    public void ARenderingRowCoversAWorkerOnlyWhenItCallsEveryMethodTheWorkerUses( )
    {
        const string helper = "int PdfExport(int page) => DocumentPdf.Render();";
        const string pdfAndSvgWorker =
            "class PosterService { int Save() => SharpMarker.Rendering.DocumentPdf.Render() + SharpMarker.Rendering.DocumentSvg.Render(); }";

        var table = Table( "[Pdf] = PdfExport", helper );

        Assert.Empty( Missing( PdfWorker, Table( NoRows ), table ) );
        Assert.Single( Missing( pdfAndSvgWorker, Table( NoRows ), table ) );
        Assert.Single( Missing( PdfWorker, Table( NoRows ), Table( NoRows, helper ) ) );
    }

    [Fact]
    public void ARenderingRowNeverCoversAWorkerThatUsesDocumentRaster( ) =>
        Assert.Single( Missing( PageWorker, Table( NoRows ), Table( "[Png] = page => DocumentRaster.Render()" ) ) );

    [Fact]
    public void PreviewsAndMethodsOfOtherTypesAreNoWorkers( )
    {
        const string other = "static class DocumentRaster { public static int Render() => 0; } class PosterService { int Save() => DocumentRaster.Render(); }";

        Assert.Empty( Workers( RendererDeclarations + DesktopWorker, ServicesDirectory + "/Previews/PosterService.cs" ) );
        Assert.Empty( Workers( RendererDeclarations + other, WorkerFile ) );
    }

    /// <summary>A class with these rows in its table of pictures, no rows in its table of texts, and these other members.</summary>
    private static string Table( string rows, string members = "" ) =>
        $"class RedactionOutputTests {{ object Outputs = new Rows {{ {rows} }}; object Texts = new Rows {{ }}; {members} }}";

    private static SyntaxTree[] TableTrees( string root, string project )
    {
        var directory = Path.Combine( root, "tests", project );

        return Directory
            .EnumerateFiles( directory, TableFiles, SearchOption.AllDirectories )
            .Where( path => ProjectModel.IsHandwritten( directory, path ) )
            .Select( path => Parse( File.ReadAllText( path ) ) )
            .ToArray( );
    }

    private static SyntaxTree Parse( string source ) => CSharpSyntaxTree.ParseText( source, cancellationToken: TestContext.Current.CancellationToken );

    private static string[] Missing( string worker, string servicesTable, string renderingTable ) =>
        RedactionRowRules.Missing( Workers( RendererDeclarations + worker, WorkerFile ), [Parse( servicesTable )], [Parse( renderingTable )] );

    private static RedactionRowRules.Worker[] Workers( string source, string path )
    {
        var (compilation, _) = ArchitectureRuleTests.Compile( source, path );

        return RedactionRowRules.Workers( compilation, ServicesDirectory );
    }
}
