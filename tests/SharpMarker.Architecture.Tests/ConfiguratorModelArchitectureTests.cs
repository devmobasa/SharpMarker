using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Settings keeps its UI-free model in <c>SharpMarker.Configurator.Model</c>: the configuration snapshot, defaults, changes and catalogue,
/// the search index, the keybinding editor, the preset validation and the save session. The views use the model, never the other way
/// round, so nothing in the model may name an Avalonia type or member, directly or through what a call hands back.
/// </summary>
public sealed class ConfiguratorModelArchitectureTests
{
    private const string Project = "Configurator";

    private const string Model = "SharpMarker.Configurator.Model";

    private const string Avalonia = "Avalonia";

    [Fact]
    public void TheSettingsModelUsesNoAvalonia( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var directory = ProjectModel.ProjectDirectory( root, Project );
        var compilation = ProjectModel.Load( root, Project );
        var trees = compilation
            .SyntaxTrees.Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) && IsInModel( tree ) )
            .ToArray( );

        var offenders = trees
            .SelectMany( tree => Violations( compilation, tree ).Select( error => Path.GetRelativePath( root, tree.FilePath ) + ": " + error ) )
            .ToArray( );

        Assert.Contains( trees, tree => Path.GetFileName( tree.FilePath ) == "SettingsDefaults.cs" );
        Assert.True( offenders.Length == 0, string.Join( Environment.NewLine, offenders ) );
    }

    [Theory]
    [InlineData( "namespace Avalonia.Controls { class Control { } } " +
        "namespace SharpMarker.Configurator.Model { class Probe { Avalonia.Controls.Control? Value; } }", "Avalonia.Controls.Control" )]
    [InlineData( "namespace Avalonia.Controls { class Control { } } namespace SharpMarker.Configurator { static class View { " +
        "internal static Avalonia.Controls.Control Make( ) => new( ); } } namespace SharpMarker.Configurator.Model { class Probe { " +
        "object Value = View.Make( ); } }", "Avalonia.Controls.Control" )]
    [InlineData( "namespace Avalonia.Media { class Color { } } namespace SharpMarker.Configurator.Model { using Avalonia.Media; class Probe { } }",
        "using Avalonia.Media" )]
    public void AnAvaloniaNameInTheModelIsFound( string source, string expected )
    {
        var (compilation, tree) = ArchitectureRuleTests.Compile( source, "Probe.cs" );

        Assert.True( IsInModel( tree ) );
        Assert.Contains( Violations( compilation, tree ), error => error.Contains( expected, StringComparison.Ordinal ) );
    }

    [Fact]
    public void AViewOutsideTheModelMayUseAvalonia( )
    {
        var (compilation, tree) = ArchitectureRuleTests.Compile(
            "namespace Avalonia.Controls { class Control { } } namespace SharpMarker.Configurator { class Page { Avalonia.Controls.Control? Value; } }",
            "Page.cs" );

        Assert.False( IsInModel( tree ) );
        Assert.Empty( Violations( compilation, tree ) );
    }

    /// <summary>Whether the file declares a namespace of the model.</summary>
    private static bool IsInModel( SyntaxTree tree ) => tree
        .GetRoot( )
        .DescendantNodes( )
        .OfType<BaseNamespaceDeclarationSyntax>( )
        .Any( declaration => IsModelNamespace( declaration.Name.ToString( ) ) );

    private static bool IsModelNamespace( string name ) => name == Model || name.StartsWith( Model + ".", StringComparison.Ordinal );

    /// <summary>Each Avalonia using, type or member that the model's declarations name, or that a name they use hands back.</summary>
    private static IEnumerable<string> Violations( Compilation compilation, SyntaxTree tree )
    {
        var model = compilation.GetSemanticModel( tree );
        foreach ( var declaration in tree
                     .GetRoot( )
                     .DescendantNodes( )
                     .OfType<BaseNamespaceDeclarationSyntax>( )
                     .Where( declaration => IsModelNamespace( declaration.Name.ToString( ) ) ) )
        {
            foreach ( var directive in UsingsOf( declaration ).Where( directive => IsAvaloniaName( directive.Name?.ToString( ) ?? "" ) ) )
            {
                yield return directive.ToString( );
            }

            foreach ( var name in declaration
                         .DescendantNodes( )
                         .OfType<SimpleNameSyntax>( ) )
            {
                if ( AvaloniaTypeOf( model, name ) is { } type )
                {
                    yield return name + " refers to " + type;
                }
            }
        }
    }

    /// <summary>The usings in force for the declaration: those of its own block and, for a file-scoped namespace, those of the file.</summary>
    private static IEnumerable<UsingDirectiveSyntax> UsingsOf( BaseNamespaceDeclarationSyntax declaration ) =>
        declaration.Usings.Concat( declaration.Parent is CompilationUnitSyntax unit ? unit.Usings : [] );

    /// <summary>The Avalonia type the name refers to, belongs to, or hands back, if any.</summary>
    private static string? AvaloniaTypeOf( SemanticModel model, SimpleNameSyntax name )
    {
        var symbol = model.GetSymbolInfo( name ).Symbol;
        ITypeSymbol?[] types =
        [
            model.GetTypeInfo( name ).Type,
            symbol as ITypeSymbol,
            symbol?.ContainingType,
            (symbol as IMethodSymbol)?.ReturnType,
            (symbol as IPropertySymbol)?.Type,
            (symbol as IFieldSymbol)?.Type
        ];

        foreach ( var type in types.OfType<ITypeSymbol>( ) )
        {
            if ( IsAvalonia( type ) )
            {
                return type.ToDisplayString( );
            }
        }

        return symbol is INamespaceSymbol space && IsAvaloniaName( space.ToDisplayString( ) ) ? space.ToDisplayString( ) : null;
    }

    private static bool IsAvalonia( ITypeSymbol type ) => type switch
    {
        IArrayTypeSymbol array => IsAvalonia( array.ElementType ),
        INamedTypeSymbol named => IsAvaloniaName( named.ContainingNamespace.ToDisplayString( ) ) || named.TypeArguments.Any( IsAvalonia ),
        _ => false
    };

    private static bool IsAvaloniaName( string name ) => name == Avalonia || name.StartsWith( Avalonia + ".", StringComparison.Ordinal );
}
