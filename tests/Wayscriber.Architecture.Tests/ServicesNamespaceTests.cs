using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wayscriber.Architecture.Tests;

/// <summary>
/// Services is one project that two executables share, so its namespaces are its modules, and none may depend on itself through others.
/// The root namespace holds the names the others share, so it uses none of them. Settings uses only the Services namespaces that the
/// dependency rules allow it.
/// </summary>
public sealed class ServicesNamespaceTests
{
    private const string Services = "Wayscriber.Services";

    private static readonly Lazy<(string From, string To, string Type)[]> CachedConfiguratorUses = new(
        ( ) => ProjectUses( "Configurator" ), LazyThreadSafetyMode.ExecutionAndPublication );

    /// <summary>
    /// The Services namespaces Settings may use: Settings shares persistence, capture, preview, shortcut, style, portal, integration,
    /// process and diagnostics services, and never uses overlay-only modules such as Tray or Recording.
    /// </summary>
    private static readonly string[] ConfiguratorServices =
    [
        Services,
        Services + ".Capture",
        Services + ".Diagnostics",
        Services + ".Integration",
        Services + ".Persistence",
        Services + ".Portals",
        Services + ".Previews",
        Services + ".Processes",
        Services + ".Shortcuts",
        Services + ".Styles"
    ];

    private const string TwoNamespacesInACycle = "namespace Wayscriber.Services.Alpha { class One { Wayscriber.Services.Beta.Two? Other; } } " +
                                                 "namespace Wayscriber.Services.Beta { class Two { Wayscriber.Services.Alpha.One? Other; } } " +
                                                 "namespace Wayscriber.Services.Gamma { class Three { Wayscriber.Services.Alpha.One? Other; } }";

    private const string SettingsUsingTheTray = "namespace Wayscriber.Services.Tray { class Icon { } } " +
                                                "namespace Wayscriber.Services.Styles { class Library { } } " +
                                                "namespace Wayscriber.Configurator { class Page { Wayscriber.Services.Tray.Icon? Tray; " +
                                                "Wayscriber.Services.Styles.Library? Styles; } }";

    [Fact]
    public void ServicesNamespacesFormNoCycle( )
    {
        var cycles = Cycles( ProjectUses( "Services" ) );

        Assert.True( cycles.Length == 0, string.Join( Environment.NewLine, cycles ) );
    }

    [Fact]
    public void TwoNamespacesThatUseEachOtherAreACycle( )
    {
        var (compilation, tree) = ArchitectureRuleTests.Compile( TwoNamespacesInACycle, "Probe.cs" );

        Assert.Equal( ["Wayscriber.Services.Alpha <-> Wayscriber.Services.Beta: Alpha uses Two, Beta uses One"], Cycles( Uses( compilation, tree ) ) );
    }

    [Fact]
    public void TheConfiguratorUsesOnlyTheServicesNamespacesTheSpecLists( )
    {
        var unlisted = Unlisted( ConfiguratorUses( ) );

        Assert.True( unlisted.Length == 0, string.Join( Environment.NewLine, unlisted ) );
    }

    // The list names only what Settings currently uses: remove a namespace once Settings stops referencing it.
    [Fact]
    public void TheConfiguratorStillUsesEveryServicesNamespaceTheSpecLists( )
    {
        var used = ConfiguratorUses( )
            .Select( use => use.To )
            .ToHashSet( StringComparer.Ordinal );

        var unused = ConfiguratorServices
            .Where( name => !used.Contains( name ) )
            .ToArray( );

        Assert.True( unused.Length == 0, string.Join( Environment.NewLine, unused ) );
    }

    [Fact]
    public void AServicesNamespaceTheSpecDoesNotListIsFound( )
    {
        var (compilation, tree) = ArchitectureRuleTests.Compile( SettingsUsingTheTray, "Probe.cs" );

        Assert.Equal( ["Wayscriber.Configurator uses Wayscriber.Services.Tray.Icon"], Unlisted( Uses( compilation, tree ) ) );
    }

    /// <summary>Each use in the file of a Services type from a namespace other than the one using it: the user's namespace, the type's and the type.</summary>
    internal static IEnumerable<(string From, string To, string Type)> Uses( Compilation compilation, SyntaxTree tree ) =>
        Uses( compilation, tree, namespaceNames: null );

    private static IEnumerable<(string From, string To, string Type)> Uses( Compilation compilation, SyntaxTree tree,
        ConcurrentDictionary<INamespaceSymbol, string>? namespaceNames )
    {
        var model = compilation.GetSemanticModel( tree );
        foreach ( var declaration in tree
                     .GetRoot( )
                     .DescendantNodes( )
                     .OfType<BaseNamespaceDeclarationSyntax>( ) )
        {
            var from = declaration.Name.ToString( );
            foreach ( var node in declaration.DescendantNodes( ) )
            {
                var symbol = model.GetSymbolInfo( node ).Symbol;
                var type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
                var containingNamespace = type?.ContainingNamespace;
                var to = containingNamespace is null ? null : NamespaceName( containingNamespace, namespaceNames );
                if ( IsServices( to ) && to != from )
                {
                    yield return (from, to!, type!.Name);
                }
            }
        }
    }

    private static string NamespaceName( INamespaceSymbol symbol, ConcurrentDictionary<INamespaceSymbol, string>? cache ) =>
        cache is null ? symbol.ToDisplayString( ) : cache.GetOrAdd( symbol, static item => item.ToDisplayString( ) );

    /// <summary>Every use of a Services type in the Settings project's handwritten code.</summary>
    private static (string From, string To, string Type)[] ConfiguratorUses( ) => CachedConfiguratorUses.Value;

    private static (string From, string To, string Type)[] ProjectUses( string project )
    {
        var root = ProjectModel.RepositoryRoot( );
        var directory = ProjectModel.ProjectDirectory( root, project );
        var compilation = ProjectModel.Load( root, project );
        var trees = compilation.SyntaxTrees
            .Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) )
            .ToArray( );

        var namespaceNames = new ConcurrentDictionary<INamespaceSymbol, string>( SymbolEqualityComparer.IncludeNullability );
        var uses = new ConcurrentBag<(string From, string To, string Type)>( );
        Parallel.ForEach( trees, tree =>
        {
            foreach ( var use in Uses( compilation, tree, namespaceNames ) )
            {
                uses.Add( use );
            }
        } );

        return uses
            .Distinct( )
            .OrderBy( use => use.From, StringComparer.Ordinal )
            .ThenBy( use => use.To, StringComparer.Ordinal )
            .ThenBy( use => use.Type, StringComparer.Ordinal )
            .ToArray( );
    }

    /// <summary>Each Services type used from a namespace the list leaves out, once, by the namespace using it.</summary>
    private static string[] Unlisted( IEnumerable<(string From, string To, string Type)> uses ) => uses
        .Where( use => !ConfiguratorServices.Contains( use.To ) )
        .Select( use => use.From + " uses " + use.To + "." + use.Type )
        .Distinct( )
        .Order( StringComparer.Ordinal )
        .ToArray( );

    /// <summary>Whether <paramref name="name"/> is the Services root namespace or one of its namespaces.</summary>
    internal static bool IsServices( string? name ) => name == Services || name?.StartsWith( Services + ".", StringComparison.Ordinal ) == true;

    /// <summary>
    /// Each group of namespaces that reach each other through their uses, once, with one type that each step of the cycle uses, so a failure
    /// names the files to look at.
    /// </summary>
    private static string[] Cycles( IEnumerable<(string From, string To, string Type)> uses )
    {
        var steps = uses
            .GroupBy( use => (use.From, use.To) )
            .ToDictionary( group => group.Key, group => group.Min( use => use.Type )! );

        var edges = steps.Keys.ToLookup( step => step.From, step => step.To );
        var names = steps.Keys
            .SelectMany( step => new[] { step.From, step.To } )
            .Distinct( )
            .ToArray( );

        var reach = names.ToDictionary( name => name, name => Reachable( name, edges ) );
        var groups = names
            .Select( name => names
                .Where( other => reach[name].Contains( other ) && reach[other].Contains( name ) )
                .Order( StringComparer.Ordinal )
                .ToArray( ) )
            .Where( group => group.Length > 1 )
            .DistinctBy( group => string.Join( ',', group ) );

        return groups
            .Select( group => Describe( group, steps ) )
            .Order( StringComparer.Ordinal )
            .ToArray( );
    }

    private static HashSet<string> Reachable( string start, ILookup<string, string> edges )
    {
        var seen = new HashSet<string>( StringComparer.Ordinal );
        var pending = new Stack<string>( edges[start] );
        while ( pending.TryPop( out var next ) )
        {
            if ( seen.Add( next ) )
            {
                foreach ( var further in edges[next] )
                {
                    pending.Push( further );
                }
            }
        }

        return seen;
    }

    private static string Describe( string[] group, Dictionary<(string From, string To), string> steps )
    {
        var inside = steps
            .Where( step => group.Contains( step.Key.From ) && group.Contains( step.Key.To ) )
            .OrderBy( step => step.Key.From, StringComparer.Ordinal )
            .ThenBy( step => step.Key.To, StringComparer.Ordinal )
            .Select( step => ShortName( step.Key.From ) + " uses " + step.Value );

        return string.Join( " <-> ", group ) + ": " + string.Join( ", ", inside );
    }

    private static string ShortName( string name ) => name == Services ? Services : name[(Services.Length + 1)..];
}
