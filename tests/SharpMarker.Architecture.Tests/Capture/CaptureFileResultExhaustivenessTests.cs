using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>The real Services and App compilations must classify a new publication outcome at each consuming policy.</summary>
public sealed class CaptureFileResultExhaustivenessTests
{
    private const string ResultName = "CaptureFileResult";

    private const string AdditionalCase = "FuturePublication";

    private const string MissingCaseDiagnostic = "CS8509";

    [Fact]
    public void ANewPublicationCaseRequiresEveryConsumerPolicyToHandleIt( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var services = ProjectModel.Load( root, "Services" );
        var app = ProjectModel.Load( root, "App" );
        Assert.Empty( Errors( services ) );
        Assert.Empty( Errors( app ) );

        var reference = Assert.Single( app.References, item => app.GetAssemblyOrModuleSymbol( item ) is IAssemblySymbol
        {
            Name: "SharpMarker.Services"
        } );

        var sourceReference = services.ToMetadataReference( );
        var positive = app.ReplaceReference( reference, sourceReference );
        Assert.Empty( Errors( positive ) );

        var changed = AddCase( services );
        AssertMissingCases( changed, ["CaptureDeliveryService.DeliverAsync", "ReplayExportService.Published",
            "ScreenRecording.Published", "ScreenRecording.SaveAsync"] );

        var changedApp = app.ReplaceReference( reference, changed.ToMetadataReference( ) );
        AssertMissingCases( changedApp, ["MarkdownExportCompletion.From"] );
    }

    private static CSharpCompilation AddCase( CSharpCompilation compilation )
    {
        var tree = Assert.Single( compilation.SyntaxTrees, item => Path.GetFileName( item.FilePath ) == "CaptureFileSaver.cs" );
        var root = tree.GetRoot( TestContext.Current.CancellationToken );
        var result = root
            .DescendantNodes( )
            .OfType<RecordDeclarationSyntax>( )
            .Single( declaration => declaration.Identifier.ValueText == ResultName );

        var member = SyntaxFactory.ParseMemberDeclaration( $"public sealed record {AdditionalCase} : {ResultName};" );
        Assert.NotNull( member );

        var changedRoot = root.ReplaceNode( result, result.AddMembers( member ) );
        var changedTree = tree.WithRootAndOptions( changedRoot, tree.Options );

        return compilation.ReplaceSyntaxTree( tree, changedTree );
    }

    private static void AssertMissingCases( CSharpCompilation compilation, string[] expected )
    {
        var errors = Errors( compilation );
        Assert.All( errors, error => Assert.Equal( MissingCaseDiagnostic, error.Id ) );
        Assert.All( errors, error => Assert.Contains( AdditionalCase, error.GetMessage( ) ) );

        var readers = errors
            .Select( error => ReaderName( compilation, error ) )
            .Order( StringComparer.Ordinal );

        Assert.Equal( expected, readers );
    }

    private static Diagnostic[] Errors( CSharpCompilation compilation ) => compilation
        .GetDiagnostics( )
        .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error )
        .ToArray( );

    private static string ReaderName( CSharpCompilation compilation, Diagnostic error )
    {
        var tree = error.Location.SourceTree;
        Assert.NotNull( tree );

        var model = compilation.GetSemanticModel( tree );
        var symbol = model.GetEnclosingSymbol( error.Location.SourceSpan.Start );
        Assert.NotNull( symbol );

        return symbol.ContainingType.Name + "." + symbol.Name;
    }
}
