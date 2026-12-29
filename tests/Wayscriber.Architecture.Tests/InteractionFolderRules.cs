using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wayscriber.Architecture.Tests;

/// <summary>
/// Bound source edges, including constants, aliases, inferred receivers and surface construction. There are three kinds of folders. The base
/// (<c>Names</c>, <c>Input</c>, <c>Localization</c>, <c>Widgets</c>, <c>Operations</c> and <c>Runtime/Core</c>) may use only the base, with no
/// exception list. A feature may use itself and the base. The hub, <c>Runtime/Host</c>, may use everything and is the only one that constructs surfaces.
/// </summary>
internal static class InteractionFolderRules
{
    internal const string RootNamespace = "Wayscriber.Interaction";

    internal const string Core = "Runtime/Core";

    internal const string Host = "Runtime/Host";

    internal const string Reference = "reference";

    internal const string Construction = "construction";

    private static readonly string[] Base = ["Names", "Input", "Localization", "Widgets", "Operations", Core];

    private const string SurfaceContract = "ISurface";

    private const string ProjectRootFolder = ".";

    private const string GlobalQualification = "global::";

    internal const string BaselineFile = "tests/Wayscriber.Architecture.Tests/Baselines/interaction-folders.tsv";

    internal sealed record Edge( string File, string Rule, string Target )
    {
        public override string ToString( ) => string.Join( '\t', File, Rule, Target );
    }

    internal sealed class ScanCache
    {
        private readonly ConcurrentDictionary<INamedTypeSymbol, string?> _typeFolders = new( SymbolEqualityComparer.IncludeNullability );

        private readonly ConcurrentDictionary<ITypeSymbol, string[]> _nonBaseFolders = new( SymbolEqualityComparer.IncludeNullability );

        private readonly ConcurrentDictionary<ITypeSymbol, bool> _surfaceTypes = new( SymbolEqualityComparer.IncludeNullability );

        internal string[] NonBaseFolders( ITypeSymbol root ) => _nonBaseFolders.GetOrAdd( root, ComputeNonBaseFolders );

        internal bool IsSurface( ITypeSymbol type ) => _surfaceTypes.GetOrAdd( type, IsSurfaceType );

        private string? FolderOf( INamedTypeSymbol type ) => _typeFolders.GetOrAdd( type, TypeFolder );

        private string[] ComputeNonBaseFolders( ITypeSymbol root )
        {
            var pending = new Stack<ITypeSymbol>( );
            pending.Push( root );
            var seen = new HashSet<ITypeSymbol>( SymbolEqualityComparer.Default );
            HashSet<string>? folders = null;
            while ( pending.TryPop( out var type ) )
            {
                if ( !seen.Add( type ) )
                {
                    continue;
                }

                if ( type is INamedTypeSymbol named )
                {
                    var folder = FolderOf( named );
                    if ( folder is not null && !IsBase( folder ) )
                    {
                        folders ??= new HashSet<string>( StringComparer.Ordinal );
                        folders.Add( folder );
                    }
                }

                foreach ( var component in ComponentTypes( type ) )
                {
                    pending.Push( component );
                }
            }

            return folders is null ? [] : folders.ToArray( );
        }
    }

    internal static IEnumerable<Edge> Violations( Compilation compilation, SyntaxTree tree, string directory ) =>
        Violations( compilation, tree, directory, new ScanCache( ) );

    internal static IEnumerable<Edge> Violations( Compilation compilation, SyntaxTree tree, string directory, ScanCache cache )
    {
        var file = RelativeFile( directory, tree );
        var from = Folder( file );
        if ( IsWithin( from, Host ) )
        {
            yield break;
        }

        var model = compilation.GetSemanticModel( tree );
        var found = new HashSet<Edge>( );
        foreach ( var node in tree
                     .GetRoot( )
                     .DescendantNodes( ) )
        {
            foreach ( var rootType in ReferencedTypeRoots( node, model ) )
            {
                foreach ( var target in cache.NonBaseFolders( rootType ) )
                {
                    if ( target != from )
                    {
                        found.Add( new( file, Reference, target ) );
                    }
                }
            }

            if ( node is BaseObjectCreationExpressionSyntax && model.GetTypeInfo( node ).Type is { } created && cache.IsSurface( created ) )
            {
                found.Add( new( file, Construction, created.ToDisplayString( ) ) );
            }
        }

        foreach ( var edge in found )
        {
            yield return edge;
        }
    }

    internal static IEnumerable<string> NamespaceViolations( SyntaxTree tree, string directory )
    {
        var file = RelativeFile( directory, tree );
        var folder = Folder( file );
        var expected = folder == ProjectRootFolder ? RootNamespace : RootNamespace + "." + folder.Replace( '/', '.' );

        foreach ( var declaration in tree
                     .GetRoot( )
                     .ChildNodes( )
                     .Where( IsTypeDeclaration ) )
        {
            if ( folder != ProjectRootFolder || !IsFileLocal( declaration ) )
            {
                yield return $"{file}: type has no folder namespace";
            }
        }

        foreach ( var declaration in tree
                     .GetRoot( )
                     .DescendantNodes( )
                     .OfType<BaseNamespaceDeclarationSyntax>( ) )
        {
            var actual = declaration.Name.ToString( );
            if ( actual != expected )
            {
                yield return $"{file}: namespace {actual}, expected {expected}";
            }
        }

        foreach ( var directive in tree
                     .GetRoot( )
                     .DescendantNodes( )
                     .OfType<UsingDirectiveSyntax>( ) )
        {
            if ( IsGlobalFeatureImport( directive ) )
            {
                yield return $"{file}: global feature imports hide folder edges";
            }
        }
    }

    internal static bool IsBase( string folder ) => Base.Any( parent => IsWithin( folder, parent ) );

    internal static bool IsFromBase( Edge edge ) => IsBase( Folder( edge.File ) );

    internal static Edge[] ReadBaseline( string root ) => File
        .ReadAllLines( Path.Combine( root, BaselineFile ) )
        .Select( line => line.Split( '\t' ) )
        .Select( parts => new Edge( parts[0], parts[1], parts[2] ) )
        .ToArray( );

    internal static Edge[] Unlisted( IEnumerable<Edge> actual, IEnumerable<Edge> baseline ) => actual
        .Except( baseline )
        .OrderBy( edge => edge.ToString( ), StringComparer.Ordinal )
        .ToArray( );

    internal static Edge[] Stale( IEnumerable<Edge> actual, IEnumerable<Edge> baseline ) => baseline
        .Except( actual )
        .OrderBy( edge => edge.ToString( ), StringComparer.Ordinal )
        .ToArray( );

    private static string RelativeFile( string directory, SyntaxTree tree )
    {
        var relative = Path.GetRelativePath( directory, tree.FilePath );

        return relative.Replace( '\\', '/' );
    }

    private static string Folder( string file )
    {
        var folder = Path.GetDirectoryName( file );
        if ( string.IsNullOrEmpty( folder ) )
        {
            return ProjectRootFolder;
        }

        return folder.Replace( '\\', '/' );
    }

    private static bool IsGlobalFeatureImport( UsingDirectiveSyntax directive )
    {
        if ( directive.GlobalKeyword.RawKind == 0 || directive.Name is null )
        {
            return false;
        }

        var name = ImportName( directive.Name );

        return name == RootNamespace || name.StartsWith( RootNamespace + ".", StringComparison.Ordinal );
    }

    private static string ImportName( NameSyntax syntax )
    {
        var tokens = syntax
            .DescendantTokens( )
            .Select( token => token.ValueText );

        var name = string.Concat( tokens );
        if ( name.StartsWith( GlobalQualification, StringComparison.Ordinal ) )
        {
            return name[GlobalQualification.Length..];
        }

        return name;
    }

    private static bool IsWithin( string folder, string parent ) => folder == parent || folder.StartsWith( parent + "/", StringComparison.Ordinal );

    private static bool IsTypeDeclaration( SyntaxNode node ) => node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax;

    private static bool IsFileLocal( SyntaxNode node ) => node switch
    {
        BaseTypeDeclarationSyntax type => type.Modifiers.Any( SyntaxKind.FileKeyword ),
        DelegateDeclarationSyntax type => type.Modifiers.Any( SyntaxKind.FileKeyword ),
        _ => false
    };

    private static string? TypeFolder( INamedTypeSymbol type )
    {
        var name = type.ContainingNamespace.ToDisplayString( );
        if ( name == RootNamespace )
        {
            return ProjectRootFolder;
        }

        if ( !name.StartsWith( RootNamespace + ".", StringComparison.Ordinal ) )
        {
            return null;
        }

        return name[(RootNamespace.Length + 1)..].Replace( '.', '/' );
    }

    private static IEnumerable<ITypeSymbol> ReferencedTypeRoots( SyntaxNode node, SemanticModel model )
    {
        var symbol = model.GetSymbolInfo( node ).Symbol;
        if ( symbol is IAliasSymbol alias )
        {
            symbol = alias.Target;
        }

        var type = symbol as ITypeSymbol ?? symbol?.ContainingType;
        if ( type is not null )
        {
            yield return type;
        }

        if ( node is ExpressionSyntax )
        {
            var info = model.GetTypeInfo( node );
            if ( info.Type is not null )
            {
                yield return info.Type;
            }

            if ( info.ConvertedType is not null )
            {
                yield return info.ConvertedType;
            }
        }
    }

    private static IEnumerable<ITypeSymbol> ComponentTypes( ITypeSymbol type ) => type switch
    {
        IArrayTypeSymbol array => [array.ElementType],
        IPointerTypeSymbol pointer => [pointer.PointedAtType],
        IFunctionPointerTypeSymbol pointer => SignatureTypes( pointer.Signature ),
        ITypeParameterSymbol parameter => parameter.ConstraintTypes,
        INamedTypeSymbol named => NamedTypeComponents( named ),
        _ => []
    };

    private static IEnumerable<ITypeSymbol> NamedTypeComponents( INamedTypeSymbol type )
    {
        if ( type.ContainingType is { } containing )
        {
            yield return containing;
        }

        foreach ( var argument in type.TypeArguments )
        {
            yield return argument;
        }

        if ( !type.IsTupleType )
        {
            yield break;
        }

        foreach ( var element in type.TupleElements )
        {
            yield return element.Type;
        }
    }

    private static IEnumerable<ITypeSymbol> SignatureTypes( IMethodSymbol signature )
    {
        yield return signature.ReturnType;

        foreach ( var parameter in signature.Parameters )
        {
            yield return parameter.Type;
        }

        var conventions = signature.UnmanagedCallingConventionTypes;
        if ( conventions.IsDefaultOrEmpty )
        {
            yield break;
        }

        foreach ( var convention in conventions )
        {
            yield return convention;
        }
    }

    private static bool IsSurfaceType( ITypeSymbol type ) => type switch
    {
        INamedTypeSymbol named => IsSurface( named ) || named.AllInterfaces.Any( IsSurface ),
        ITypeParameterSymbol parameter => parameter.ConstraintTypes.Any( IsSurfaceType ),
        _ => false
    };

    private static bool IsSurface( INamedTypeSymbol type ) =>
        type.Name == SurfaceContract && type.ContainingNamespace.ToDisplayString( ) == RootNamespace + ".Runtime.Core";
}
