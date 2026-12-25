using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Every session store and session-operations object production code makes names the save policy it writes with, the configured one or
/// the default on purpose, so no session write can fall back to the default policy by omission.
/// </summary>
public sealed class SessionPolicyArchitectureTests
{
    private static readonly string[] Projects = ["Services", "Hosting", "App", "Configurator"];

    private static readonly string[] PolicyTypes = ["SessionStore", "SessionOperations"];

    [Fact]
    public void EveryProductionSessionStoreAndSessionOperationsNamesItsSavePolicy( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var unnamed = Projects
            .SelectMany( project => Unnamed( root, project ) )
            .ToArray( );

        Assert.True( unnamed.Length == 0, string.Join( Environment.NewLine, unnamed ) );
    }

    private static IEnumerable<string> Unnamed( string root, string project )
    {
        var directory = ProjectModel.ProjectDirectory( root, project );
        var compilation = ProjectModel.Load( root, project );
        foreach ( var tree in compilation.SyntaxTrees.Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) ) )
        {
            var model = compilation.GetSemanticModel( tree );
            foreach ( var creation in tree
                         .GetRoot( )
                         .DescendantNodes( )
                         .OfType<BaseObjectCreationExpressionSyntax>( ) )
            {
                if ( model.GetOperation( creation ) is IObjectCreationOperation operation && LeavesPolicyToItsDefault( operation ) )
                {
                    yield return $"{tree.FilePath}:{creation.GetLocation( ).GetLineSpan( ).StartLinePosition.Line + 1}";
                }
            }
        }
    }

    private static bool LeavesPolicyToItsDefault( IObjectCreationOperation operation ) =>
        operation.Constructor?.ContainingType.Name is { } type &&
        PolicyTypes.Contains( type ) &&
        !operation.Arguments.Any( argument => argument is { Parameter.Name: "policy", ArgumentKind: ArgumentKind.Explicit } );
}
