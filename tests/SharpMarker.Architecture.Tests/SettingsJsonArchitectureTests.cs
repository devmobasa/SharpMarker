using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Settings turns the configuration into JSON only through <c>SettingsJson</c>, which a revision's snapshot reads each section through and
/// keeps while the section is unchanged. A serialization anywhere else would go around the snapshot and could turn the whole configuration
/// into JSON again on every refresh.
/// </summary>
public sealed class SettingsJsonArchitectureTests
{
    private const string Project = "Configurator";

    private const string Owner = "SettingsJson.cs";

    [Fact]
    public void SettingsSerializeTheConfigurationOnlyThroughSettingsJson( )
    {
        var offenders = Offenders( ProjectModel.RepositoryRoot( ) ).ToArray( );

        Assert.True( offenders.Length == 0, string.Join( Environment.NewLine, offenders ) );
    }

    private static IEnumerable<string> Offenders( string root )
    {
        var directory = ProjectModel.ProjectDirectory( root, Project );
        var compilation = ProjectModel.Load( root, Project );
        var config = compilation.GetTypeByMetadataName( "SharpMarker.Config.AppConfig" );
        var serializer = compilation.GetTypeByMetadataName( "System.Text.Json.JsonSerializer" );
        foreach ( var tree in compilation.SyntaxTrees.Where( tree => IsOutsideOwner( directory, tree ) ) )
        {
            var model = compilation.GetSemanticModel( tree );
            foreach ( var call in tree
                         .GetRoot( )
                         .DescendantNodes( )
                         .OfType<InvocationExpressionSyntax>( ) )
            {
                if ( IsConfigSerialization( model, call, serializer, config ) )
                {
                    yield return Path.GetRelativePath( root, tree.FilePath ) + ": " + call;
                }
            }
        }
    }

    private static bool IsOutsideOwner( string directory, SyntaxTree tree ) =>
        ProjectModel.IsHandwritten( directory, tree.FilePath ) && Path.GetFileName( tree.FilePath ) != Owner;

    /// <summary>A JsonSerializer Serialize call that is handed the configuration or its type information.</summary>
    private static bool IsConfigSerialization( SemanticModel model, InvocationExpressionSyntax call, INamedTypeSymbol? serializer, INamedTypeSymbol? config )
    {
        if ( model.GetSymbolInfo( call ).Symbol is not IMethodSymbol method ||
             !SymbolEqualityComparer.Default.Equals( method.ContainingType, serializer ) ||
             !method.Name.StartsWith( "Serialize", StringComparison.Ordinal ) )
        {
            return false;
        }

        return call.ArgumentList.Arguments.Any( argument => IsConfigOrItsTypeInfo( model.GetTypeInfo( argument.Expression ).Type, config ) );
    }

    private static bool IsConfigOrItsTypeInfo( ITypeSymbol? type, INamedTypeSymbol? config ) =>
        SymbolEqualityComparer.Default.Equals( type, config ) ||
        type is INamedTypeSymbol { TypeArguments: [var argument] } && SymbolEqualityComparer.Default.Equals( argument, config );
}
