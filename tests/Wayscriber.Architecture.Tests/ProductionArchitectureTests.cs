using System.Collections.Concurrent;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Xml.Linq;

namespace Wayscriber.Architecture.Tests;

public sealed class ProductionArchitectureTests
{
    [Fact]
    public void SharedTokensHaveOnlyFrameworkDependencies( )
    {
        var tokens = Assembly.Load( "Tessera.Tokens" );

        Assert.All( tokens.GetReferencedAssemblies( ), reference => Assert.StartsWith( "System.", reference.Name ) );
    }

    // Foundation sits below every project, so a package or another project here would reach all of them.
    [Fact]
    public void FoundationHasOnlyFrameworkDependencies( )
    {
        var foundation = Assembly.Load( "Wayscriber.Foundation" );

        Assert.All( foundation.GetReferencedAssemblies( ), reference => Assert.StartsWith( "System.", reference.Name ) );
    }

    // An unused package never reaches the compiled references, and an imported target can add one the project file never names. The
    // restore records both: every dependency in it must be one the SDK adds itself, and no library may be a project.
    [Fact]
    public void FoundationRestoresOnlyWhatTheSdkAddsItself( )
    {
        var assets = Path.Combine( ProjectModel.RepositoryRoot( ), "src", "Wayscriber.Foundation", "obj", "project.assets.json" );
        using var restore = JsonDocument.Parse( File.ReadAllText( assets ) );

        Assert.Empty( DependenciesNotFromTheSdk( restore.RootElement ) );
        Assert.Empty( ProjectLibraries( restore.RootElement ) );
    }

    // Runtime references prove emitted dependencies; project edges also guard references not used by empty foundation libraries yet.
    [Fact]
    public void ProductionLayersRespectDeclaredAndCompiledDependencies( )
    {
        var root = ProjectModel.RepositoryRoot( );
        foreach ( var name in ArchitectureRules.AllowedReferences.Keys )
        {
            var directory = Path.Combine( root, "src", "Wayscriber." + name );
            var project = XDocument.Load( Path.Combine( directory, "Wayscriber." + name + ".csproj" ) );
            var paths = project
                .Descendants( "ProjectReference" )
                .Where( reference => ( string? ) reference.Attribute( "OutputItemType" ) != "Analyzer" )
                .Select( reference => RepositoryPath( root, directory, ( string ) reference.Attribute( "Include" )! ) )
                .ToArray( );

            var declared = paths.Select( path => Path.GetFileNameWithoutExtension( path ) );

            Assert.Empty( ArchitectureRules.ProjectPathViolations( name, paths ) );
            Assert.Empty( ArchitectureRules.ReferenceViolations( name, declared ) );
            using var file = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "Wayscriber." + name + ".dll" ) );
            using var reader = new PEReader( file );
            var metadata = reader.GetMetadataReader( );
            var compiled = metadata.AssemblyReferences.Select( handle => metadata.GetString( metadata.GetAssemblyReference( handle )
                .Name ) );

            Assert.Empty( ArchitectureRules.ReferenceViolations( name, compiled ) );
        }
    }

    // Reads the compiled attributes, so grants from AssemblyInfo files and from csproj InternalsVisibleTo items are both seen.
    [Fact]
    public void ProductionAssembliesShowTheirInternalsOnlyToTheirTests( )
    {
        foreach ( var name in ArchitectureRules.AllowedReferences.Keys )
        {
            var grants = Assembly
                .Load( "Wayscriber." + name )
                .GetCustomAttributes<InternalsVisibleToAttribute>( )
                .Select( grant => grant.AssemblyName );

            Assert.Empty( ArchitectureRules.InternalsViolations( name, grants ) );
        }
    }

    // Settings loads Rendering, so a public copied type would sit beside Avalonia's own copy of it. Tessera exports its own API.
    [Fact]
    public void VendoredLibrariesExportNoTypeAndShowTheirInternalsOnlyToTheirUsers( )
    {
        foreach ( var (name, library) in ArchitectureRules.Vendored )
        {
            var assembly = Assembly.Load( name );
            var grants = assembly
                .GetCustomAttributes<InternalsVisibleToAttribute>( )
                .Select( grant => grant.AssemblyName )
                .Order( StringComparer.Ordinal );

            Assert.Equal( library.ExportsTypes, assembly.GetExportedTypes( ).Length > 0 );
            Assert.Equal( library.Grants.Order( StringComparer.Ordinal ), grants );
        }
    }

    private static string RepositoryPath( string root, string directory, string include ) => Path
        .GetRelativePath( root, Path.GetFullPath( include.Replace( '\\', '/' ), directory ) )
        .Replace( '\\', '/' );

    // The list of direct clock reads that predate the rule only shrinks: an entry that no longer reads the clock must go.
    [Fact]
    public void EveryFileAllowedToReadTheClockStillDoes( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var stale = ClockAccessRules.CompositionRoots
            .Concat( ClockAccessRules.Remaining )
            .Where( path => !IsReadingTheClock( Path.Combine( root, path ) ) );

        Assert.Empty( stale );
    }

    private static bool IsReadingTheClock( string path ) =>
        File.Exists( path ) && ClockAccessRules.Reads.Any( File.ReadAllText( path ).Contains );

    // The list of waits on the system clock that predate their rule only shrinks: an entry whose file no longer starts one must go.
    [Fact]
    public void EveryFileAllowedASystemTimerStillStartsOne( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var starting = FilesStartingASystemTimer( root );

        Assert.Empty( ClockAccessRules.RemainingTimers.Except( starting ) );
    }

    private static List<string> FilesStartingASystemTimer( string root )
    {
        var files = new ConcurrentBag<string>( );
        var work = new ConcurrentBag<(Microsoft.CodeAnalysis.CSharp.CSharpCompilation Compilation, Microsoft.CodeAnalysis.SyntaxTree Tree)>( );
        Parallel.ForEach( ArchitectureRules.AllowedReferences.Keys, name =>
        {
            var directory = ProjectModel.ProjectDirectory( root, name );
            var compilation = ProjectModel.Load( root, name );
            foreach ( var tree in compilation.SyntaxTrees.Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) ) )
            {
                work.Add( (compilation, tree) );
            }
        } );

        Parallel.ForEach( work, item =>
        {
            if ( ClockAccessRules.UsesASystemTimer( item.Compilation, item.Tree ) )
            {
                files.Add( Path
                    .GetRelativePath( root, item.Tree.FilePath )
                    .Replace( '\\', '/' ) );
            }
        } );

        return files
            .Order( StringComparer.Ordinal )
            .ToList( );
    }

    // The overlay formats nothing in the user's culture, so it runs without ICU, which saves memory.
    [Fact]
    public void TheOverlayRunsWithInvariantGlobalization( )
    {
        var directory = ProjectModel.ProjectDirectory( ProjectModel.RepositoryRoot( ), "App" );
        var values = XDocument
            .Load( Path.Combine( directory, "Wayscriber.App.csproj" ) )
            .Descendants( "InvariantGlobalization" )
            .Select( element => element.Value )
            .ToArray( );

        Assert.Equal( ["true"], values );
    }

    // Generated trees take part in binding, but the rules judge handwritten code: generator output cannot move into Kinds.
    [Fact]
    public void ProductionCodeDoesNotUseForbiddenFrameworksOrConcreteShapeClassifications( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var work = new ConcurrentBag<(string Name, Microsoft.CodeAnalysis.CSharp.CSharpCompilation Compilation,
            ArchitectureRules.ProjectScanCache Cache, Microsoft.CodeAnalysis.SyntaxTree Tree)>( );
        Parallel.ForEach( ArchitectureRules.AllowedReferences.Keys, name =>
        {
            var directory = ProjectModel.ProjectDirectory( root, name );
            var compilation = ProjectModel.Load( root, name );
            var cache = new ArchitectureRules.ProjectScanCache( name );
            foreach ( var tree in compilation.SyntaxTrees.Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) ) )
            {
                work.Add( (name, compilation, cache, tree) );
            }
        } );

        var violations = new ConcurrentBag<string>( );
        Parallel.ForEach( work, item =>
        {
            foreach ( var violation in ArchitectureRules.SourceViolations( item.Name, item.Compilation, item.Tree, item.Cache ) )
            {
                violations.Add( violation );
            }
        } );

        var ordered = violations
            .Order( StringComparer.Ordinal )
            .ToArray( );

        Assert.True( ordered.Length == 0, string.Join( Environment.NewLine, ordered ) );
    }

    private static List<string> DependenciesNotFromTheSdk( JsonElement restore )
    {
        var frameworks = restore
            .GetProperty( "project" )
            .GetProperty( "frameworks" )
            .EnumerateObject( );

        var added = new List<string>( );
        foreach ( var framework in frameworks )
        {
            if ( framework.Value.TryGetProperty( "dependencies", out var dependencies ) )
            {
                added.AddRange( NotAddedByTheSdk( dependencies ) );
            }
        }

        return added;
    }

    private static IEnumerable<string> NotAddedByTheSdk( JsonElement dependencies ) => dependencies
        .EnumerateObject( )
        .Where( dependency => !IsAddedByTheSdk( dependency.Value ) )
        .Select( dependency => dependency.Name );

    private static bool IsAddedByTheSdk( JsonElement dependency ) =>
        dependency.TryGetProperty( "autoReferenced", out var automatic ) && automatic.ValueKind == JsonValueKind.True;

    private static List<string> ProjectLibraries( JsonElement restore ) => restore
        .GetProperty( "libraries" )
        .EnumerateObject( )
        .Where( library => library.Value.GetProperty( "type" ).GetString( ) == "project" )
        .Select( library => library.Name )
        .ToList( );
}
