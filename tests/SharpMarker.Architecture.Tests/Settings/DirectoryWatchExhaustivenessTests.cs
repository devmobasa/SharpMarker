using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>The real Config compiler model must reject a new directory state until all three value readers classify it.</summary>
public sealed class DirectoryWatchExhaustivenessTests
{
    private const string Project = "Config";

    private const string StateName = "DirectoryWatch";

    private const string AdditionalCase = "FutureWatch";

    private const string MissingCaseDiagnostic = "CS8509";

    [Fact]
    public void AnAdditionalDirectoryStateRequiresAllThreeReadersToHandleIt( )
    {
        var compilation = ProjectModel.Load( ProjectModel.RepositoryRoot( ), Project );
        Assert.Empty( Errors( compilation ) );

        var tree = Assert.Single( compilation.SyntaxTrees, item => Path.GetFileName( item.FilePath ) == StateName + ".cs" );
        var root = tree.GetRoot( TestContext.Current.CancellationToken );
        var state = root
            .DescendantNodes( )
            .OfType<RecordDeclarationSyntax>( )
            .Single( declaration => declaration.Identifier.ValueText == StateName );

        var member = SyntaxFactory.ParseMemberDeclaration( $"internal sealed record {AdditionalCase} : {StateName};" );
        Assert.NotNull( member );

        var changedRoot = root.ReplaceNode( state, state.AddMembers( member ) );
        var changedTree = tree.WithRootAndOptions( changedRoot, tree.Options );
        var changed = compilation.ReplaceSyntaxTree( tree, changedTree );
        var errors = Errors( changed );
        Assert.All( errors, error => Assert.Equal( MissingCaseDiagnostic, error.Id ) );
        Assert.All( errors, error => Assert.Contains( AdditionalCase, error.GetMessage( ) ) );

        var model = changed.GetSemanticModel( changedTree );
        var readers = errors
            .Select( error => ReaderName( model, error ) )
            .Order( StringComparer.Ordinal );

        Assert.Equal( ["NextDeadline", "RetryLater", "Watcher"], readers );
    }

    private static Diagnostic[] Errors( CSharpCompilation compilation ) => compilation
        .GetDiagnostics( )
        .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error )
        .ToArray( );

    private static string ReaderName( SemanticModel model, Diagnostic error )
    {
        var symbol = model.GetEnclosingSymbol( error.Location.SourceSpan.Start );
        Assert.NotNull( symbol );
        if ( symbol is IMethodSymbol { AssociatedSymbol: { } owner } )
        {
            return owner.Name;
        }

        return symbol.Name;
    }
}
