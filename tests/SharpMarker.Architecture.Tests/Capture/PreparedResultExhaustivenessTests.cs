using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>Every preparation boundary must classify a new real union case in both platform consumers.</summary>
public sealed class PreparedResultExhaustivenessTests
{
    private const string AdditionalCase = "FuturePreparation";

    private const string MissingCaseDiagnostic = "CS8509";

    [Theory]
    [InlineData( "PdfPrepared", "PdfExportService.cs", "CaptureCoordinator.Export.cs", "SavePdf", "PreviewVectorExport.cs", "Save" )]
    [InlineData( "SvgPrepared", "SvgExportService.cs", "CaptureCoordinator.Svg.cs", "SaveSvg", "PreviewVectorExport.cs", "SaveSvg" )]
    [InlineData( "ExportPrepared", "ExportPreparationService.cs", "CaptureCoordinator.Export.cs", "StartExport.Work",
        "PreviewSession.Exports.cs", "StartCanvasPreparation" )]
    public void ANewCaseRequiresBothConsumersToHandleIt( string result, string producerFile, string appFile, string appMethod,
        string previewFile, string previewMethod )
    {
        var root = ProjectModel.RepositoryRoot( );
        var services = ProjectModel.Load( root, "Services" );
        var app = ProjectModel.Load( root, "App" );
        var preview = LoadPreview( root );
        Assert.Empty( Errors( services ) );
        Assert.Empty( Errors( app ) );
        Assert.Empty( Errors( preview ) );
        Assert.Empty( Errors( WithServices( app, services ) ) );
        Assert.Empty( Errors( WithServices( preview, services ) ) );

        var changed = AddCase( services, result, producerFile );
        Assert.Empty( Errors( changed ) );
        AssertCheckedReader( WithServices( app, changed ), appFile, appMethod );
        AssertCheckedReader( WithServices( preview, changed ), previewFile, previewMethod );
    }

    private static CSharpCompilation LoadPreview( string root )
    {
        var directory = Path.Combine( root, "spikes", "DesktopPreview" );
        var arguments = Path.Combine( directory, "obj", ProjectModel.Configuration, "net11.0", "SharpMarker.DesktopPreview.CompilerArguments.rsp" );

        return ProjectModel.Create( "DesktopPreview", directory, File.ReadAllLines( arguments ) );
    }

    private static CSharpCompilation WithServices( CSharpCompilation reader, CSharpCompilation services )
    {
        var reference = Assert.Single( reader.References, item => reader.GetAssemblyOrModuleSymbol( item ) is IAssemblySymbol
        {
            Name: "SharpMarker.Services"
        } );

        return reader.ReplaceReference( reference, services.ToMetadataReference( ) );
    }

    private static CSharpCompilation AddCase( CSharpCompilation services, string result, string producerFile )
    {
        var tree = Assert.Single( services.SyntaxTrees, item => Path.GetFileName( item.FilePath ) == producerFile );
        var source = tree.GetText( TestContext.Current.CancellationToken ).ToString( );
        var start = source.IndexOf( "public union " + result + "(", StringComparison.Ordinal );
        Assert.True( start >= 0 );
        var end = source.IndexOf( ");", start, StringComparison.Ordinal );
        Assert.True( end > start );
        var changedSource = source.Insert( end, ", " + AdditionalCase ) + "\npublic sealed record " + AdditionalCase + ";\n";
        var changedTree = CSharpSyntaxTree.ParseText( changedSource, ( CSharpParseOptions ) tree.Options, tree.FilePath );

        return services.ReplaceSyntaxTree( tree, changedTree );
    }

    private static void AssertCheckedReader( CSharpCompilation reader, string expectedFile, string expectedMethod )
    {
        var error = Assert.Single( Errors( reader ) );
        Assert.Equal( MissingCaseDiagnostic, error.Id );
        Assert.Contains( AdditionalCase, error.GetMessage( ) );
        var tree = error.Location.SourceTree;
        Assert.NotNull( tree );
        Assert.Equal( expectedFile, Path.GetFileName( tree.FilePath ) );

        var root = tree.GetRoot( TestContext.Current.CancellationToken );
        var expression = root.FindToken( error.Location.SourceSpan.Start ).Parent;
        Assert.NotNull( expression );
        var dispatch = expression
            .AncestorsAndSelf( )
            .OfType<SwitchExpressionSyntax>( )
            .First( );

        Assert.Equal( expectedMethod, MethodPath( dispatch ) );
        var empty = Assert.Single( dispatch.Arms, arm => arm.Pattern is ConstantPatternSyntax
        {
            Expression: LiteralExpressionSyntax literal
        } && literal.IsKind( SyntaxKind.NullLiteralExpression ) );

        // The same future case binds when a discard masks it; only explicit case handling supplies the guarantee.
        var maskedRoot = root.ReplaceNode( empty.Pattern, SyntaxFactory.DiscardPattern( ) );
        var maskedTree = tree.WithRootAndOptions( maskedRoot, tree.Options );
        var masked = reader.ReplaceSyntaxTree( tree, maskedTree );
        Assert.Empty( Errors( masked ) );
    }

    private static string MethodPath( SyntaxNode node )
    {
        var methods = node
            .AncestorsAndSelf( )
            .Reverse( )
            .Select( MethodName )
            .OfType<string>( );

        return string.Join( ".", methods );
    }

    private static string? MethodName( SyntaxNode node ) => node switch
    {
        MethodDeclarationSyntax method => method.Identifier.ValueText,
        LocalFunctionStatementSyntax local => local.Identifier.ValueText,
        _ => null
    };

    private static Diagnostic[] Errors( CSharpCompilation compilation ) => compilation
        .GetDiagnostics( )
        .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error )
        .ToArray( );
}
