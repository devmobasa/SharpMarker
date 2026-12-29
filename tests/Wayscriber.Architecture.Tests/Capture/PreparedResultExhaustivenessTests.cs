using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wayscriber.Architecture.Tests;

/// <summary>Every preparation boundary must classify a new real union case in both platform consumers.</summary>
public sealed class PreparedResultExhaustivenessTests
{
    private const string AdditionalCase = "FuturePreparation";

    private const string MissingCaseDiagnostic = "CS8509";

    private sealed record BaselineModels( CSharpCompilation Services, CSharpCompilation App, CSharpCompilation Preview, Diagnostic[] BaselineErrors );

    private static readonly Lazy<BaselineModels> Baseline = new( LoadBaseline, LazyThreadSafetyMode.ExecutionAndPublication );

    [Theory]
    [InlineData( "PdfPrepared", "PdfExportService.cs", "CaptureCoordinator.Export.cs", "SavePdf", "PreviewVectorExport.cs", "Save" )]
    [InlineData( "SvgPrepared", "SvgExportService.cs", "CaptureCoordinator.Svg.cs", "SaveSvg", "PreviewVectorExport.cs", "SaveSvg" )]
    [InlineData( "ExportPrepared", "ExportPreparationService.cs", "CaptureCoordinator.Export.cs", "StartExport.Work",
        "SessionExports.cs", "StartCanvasPreparation" )]
    public void ANewCaseRequiresBothConsumersToHandleIt( string result, string producerFile, string appFile, string appMethod,
        string previewFile, string previewMethod )
    {
        var baseline = Baseline.Value;
        Assert.Empty( baseline.BaselineErrors );

        var changed = AddCase( baseline.Services, result, producerFile );
        Assert.Empty( Errors( changed ) );
        AssertCheckedReader( WithServices( baseline.App, changed ), appFile, appMethod );
        AssertCheckedReader( WithServices( baseline.Preview, changed ), previewFile, previewMethod );
    }

    private static BaselineModels LoadBaseline( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var services = ProjectModel.Load( root, "Services" );
        var app = ProjectModel.Load( root, "App" );
        var preview = ProjectModel.Load( root, ProjectModel.Desktop );
        var errors = Errors( services )
            .Concat( Errors( app ) )
            .Concat( Errors( preview ) )
            .Concat( Errors( WithServices( app, services ) ) )
            .Concat( Errors( WithServices( preview, services ) ) )
            .ToArray( );

        return new( services, app, preview, errors );
    }

    private static CSharpCompilation WithServices( CSharpCompilation reader, CSharpCompilation services )
    {
        var reference = Assert.Single( reader.References, item => reader.GetAssemblyOrModuleSymbol( item ) is IAssemblySymbol
        {
            Name: "Wayscriber.Services"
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
        var maskedErrors = masked
            .GetSemanticModel( maskedTree )
            .GetDiagnostics( cancellationToken: TestContext.Current.CancellationToken )
            .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error )
            .ToArray( );

        Assert.Empty( maskedErrors );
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
