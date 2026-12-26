using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Keeps the sharded Ubuntu release jobs in <c>.github/workflows/validate.yml</c> in step with the solution and the Configurator test
/// suites so no test project or test class can silently fall through a filter.
/// </summary>
public sealed class ValidateWorkflowCoverageTests
{
    private static readonly string[] TestAttributes =
    [
        "Fact", "FactAttribute", "Theory", "TheoryAttribute",
        "AvaloniaFact", "AvaloniaFactAttribute", "AvaloniaTheory", "AvaloniaTheoryAttribute"
    ];

    [Fact]
    public void EverySolutionTestProjectIsCoveredByExactlyOneUbuntuReleaseJob( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var solutionProjects = SolutionTestProjects( root );
        var workflowLines = WorkflowLines( root );

        var configuratorProjects = ParseConfiguratorShards( JobLines( workflowLines, LocalNames.ConfiguratorJob ) )
            .Select( shard => shard.Project )
            .Distinct( StringComparer.Ordinal )
            .ToArray( );

        var headlessProjects = ParseHeadlessProjects( JobLines( workflowLines, LocalNames.HeadlessJob ) );
        var appProjects = ParseAppProjects( JobLines( workflowLines, LocalNames.AppJob ) );

        var assigned = new Dictionary<string, List<string>>( StringComparer.Ordinal );
        RecordAssignments( assigned, LocalNames.ConfiguratorJob, configuratorProjects );
        RecordAssignments( assigned, LocalNames.HeadlessJob, headlessProjects );
        RecordAssignments( assigned, LocalNames.AppJob, appProjects );

        var uncovered = solutionProjects
            .Where( project => !assigned.ContainsKey( project ) )
            .ToArray( );

        var duplicates = assigned
            .Where( entry => entry.Value.Count > 1 )
            .Select( entry => $"{entry.Key} ({string.Join( ", ", entry.Value )})" )
            .ToArray( );

        var unknown = assigned
            .Keys.Where( project => !solutionProjects.Contains( project ) )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        Assert.True( uncovered.Length == 0, $"Test projects missing from Ubuntu release jobs: {string.Join( ", ", uncovered )}" );
        Assert.True( duplicates.Length == 0, $"Test projects covered more than once: {string.Join( ", ", duplicates )}" );
        Assert.True( unknown.Length == 0, $"Unknown test projects referenced in validate.yml: {string.Join( ", ", unknown )}" );
    }

    [Fact]
    public void EveryConfiguratorTestClassMatchesExactlyOneShardFilter( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var shards = ParseConfiguratorShards( JobLines( WorkflowLines( root ), LocalNames.ConfiguratorJob ) );

        Assert.NotEmpty( shards );

        var duplicateNames = shards
            .GroupBy( shard => shard.Name, StringComparer.Ordinal )
            .Where( group => group.Count( ) > 1 )
            .Select( group => group.Key )
            .ToArray( );

        Assert.Empty( duplicateNames );

        var problems = new List<string>( );
        foreach ( var group in shards.GroupBy( shard => shard.Project, StringComparer.Ordinal ) )
        {
            CheckProjectShards( root, group.Key, group.ToArray( ), problems );
        }

        Assert.True( problems.Count == 0, string.Join( Environment.NewLine, problems ) );
    }

    [Theory]
    [InlineData( "FullyQualifiedName~NS.A|FullyQualifiedName~NS.B", "NS.AlphaTests.", true )]
    [InlineData( "FullyQualifiedName~NS.A|FullyQualifiedName~NS.B", "NS.GammaTests.", false )]
    [InlineData( "FullyQualifiedName!~NS.A&FullyQualifiedName!~NS.B", "NS.GammaTests.", true )]
    [InlineData( "FullyQualifiedName!~NS.A&FullyQualifiedName!~NS.B", "NS.AlphaTests.", false )]
    [InlineData( "(FullyQualifiedName~NS.A|FullyQualifiedName~NS.B)&FullyQualifiedName!~NS.Alpha", "NS.BetaTests.", true )]
    [InlineData( "(FullyQualifiedName~NS.A|FullyQualifiedName~NS.B)&FullyQualifiedName!~NS.Alpha", "NS.AlphaTests.", false )]
    public void FilterEvaluatorHandlesBooleanOperatorsAndNegation( string expression, string candidate, bool expected ) =>
        Assert.Equal( expected, ValidateWorkflowFilter.Matches( expression, candidate ) );

    private static void CheckProjectShards( string root, string project, ShardEntry[] shards, List<string> problems )
    {
        var classes = DiscoverTestClasses( Path.Combine( root, project ) );
        Assert.NotEmpty( classes );

        var hitsPerShard = shards.ToDictionary( shard => shard.Name, _ => 0, StringComparer.Ordinal );
        foreach ( var testClass in classes )
        {
            var matching = shards
                .Where( shard => ValidateWorkflowFilter.Matches( shard.Filter, testClass + "." ) )
                .Select( shard => shard.Name )
                .ToArray( );

            if ( matching.Length == 0 )
            {
                problems.Add( $"{project}: {testClass} matches no shard" );
            }
            else if ( matching.Length > 1 )
            {
                problems.Add( $"{project}: {testClass} matches multiple shards ({string.Join( ", ", matching )})" );
            }
            else
            {
                hitsPerShard[matching[0]]++;
            }
        }

        foreach ( var (shardName, count) in hitsPerShard )
        {
            if ( count == 0 )
            {
                problems.Add( $"{project}: shard '{shardName}' matched no test classes" );
            }
        }
    }

    internal static string[] WorkflowLines( string root ) =>
        File.ReadAllLines( Path.Combine( root, ".github", "workflows", "validate.yml" ) );

    internal static HashSet<string> SolutionTestProjects( string root )
    {
        var solution = XDocument.Load( Path.Combine( root, ProjectModel.SolutionFile ) );

        return solution
            .Descendants( "Project" )
            .Select( element => ( string ) element.Attribute( "Path" )! )
            .Where( path => path.EndsWith( LocalNames.TestProjectSuffix, StringComparison.Ordinal ) )
            .Select( path => Path
                .GetDirectoryName( path )!
                .Replace( '\\', '/' ) )
            .ToHashSet( StringComparer.Ordinal );
    }

    internal static string[] JobLines( string[] workflowLines, string jobName )
    {
        var start = Array.IndexOf( workflowLines, $"  {jobName}:" );
        Assert.True( start >= 0, $"validate.yml has no job {jobName}." );

        return workflowLines
            .Skip( start + 1 )
            .TakeWhile( line => line.Length == 0 || line.StartsWith( "   ", StringComparison.Ordinal ) )
            .ToArray( );
    }

    private static ShardEntry[] ParseConfiguratorShards( string[] jobLines )
    {
        var shards = new List<ShardEntry>( );
        string? name = null;
        string? project = null;
        string? filter = null;

        foreach ( var raw in jobLines )
        {
            if ( raw.StartsWith( "    steps:", StringComparison.Ordinal ) )
            {
                break;
            }

            var trimmed = raw.Trim( );
            if ( trimmed.StartsWith( LocalNames.ShardKey, StringComparison.Ordinal ) )
            {
                FlushShard( shards, name, project, filter );
                name = Unquote( trimmed[LocalNames.ShardKey.Length..] );
                project = null;
                filter = null;
            }
            else if ( name is not null && trimmed.StartsWith( LocalNames.ProjectKey, StringComparison.Ordinal ) )
            {
                project = Unquote( trimmed[LocalNames.ProjectKey.Length..] );
            }
            else if ( name is not null && trimmed.StartsWith( LocalNames.FilterKey, StringComparison.Ordinal ) )
            {
                filter = Unquote( trimmed[LocalNames.FilterKey.Length..] );
            }
        }

        FlushShard( shards, name, project, filter );

        return shards.ToArray( );
    }

    private static void FlushShard( List<ShardEntry> shards, string? name, string? project, string? filter )
    {
        if ( name is null )
        {
            return;
        }

        Assert.False( string.IsNullOrWhiteSpace( project ), $"Shard '{name}' is missing a project." );
        Assert.False( string.IsNullOrWhiteSpace( filter ), $"Shard '{name}' is missing a filter." );
        shards.Add( new( name, project, filter ) );
    }

    private static string[] ParseHeadlessProjects( string[] jobLines )
    {
        var projects = new List<string>( );
        foreach ( var raw in jobLines )
        {
            if ( raw.StartsWith( "    steps:", StringComparison.Ordinal ) )
            {
                break;
            }

            var trimmed = raw.Trim( );
            if ( trimmed.StartsWith( LocalNames.ProjectsKey, StringComparison.Ordinal ) )
            {
                var list = Unquote( trimmed[LocalNames.ProjectsKey.Length..] );
                projects.AddRange( list.Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) );
            }
        }

        return projects.ToArray( );
    }

    private static string[] ParseAppProjects( string[] jobLines ) => Regex
        .Matches( string.Join( '\n', jobLines ), LocalNames.DotnetTestProjectPattern, RegexOptions.CultureInvariant )
        .Select( match => match.Groups["project"].Value )
        .Distinct( StringComparer.Ordinal )
        .ToArray( );

    private static void RecordAssignments( Dictionary<string, List<string>> assigned, string jobName, IEnumerable<string> projects )
    {
        foreach ( var project in projects )
        {
            if ( !assigned.TryGetValue( project, out var owners ) )
            {
                owners = [];
                assigned[project] = owners;
            }

            owners.Add( jobName );
        }
    }

    internal static string Unquote( string value )
    {
        var trimmed = value.Trim( );
        if ( trimmed.Length >= 2 &&
             ((trimmed[0] == '\'' && trimmed[^1] == '\'') || (trimmed[0] == '"' && trimmed[^1] == '"')) )
        {
            return trimmed[1..^1];
        }

        return trimmed;
    }

    internal static string[] DiscoverTestClasses( string projectDirectory )
    {
        var classes = new Dictionary<string, ClassInfo>( StringComparer.Ordinal );
        foreach ( var file in Directory.EnumerateFiles( projectDirectory, "*.cs", SearchOption.AllDirectories ) )
        {
            if ( !ProjectModel.IsHandwritten( projectDirectory, file ) )
            {
                continue;
            }

            var root = CSharpSyntaxTree
                .ParseText( File.ReadAllText( file ) )
                .GetRoot( );

            foreach ( var declaration in root
                         .DescendantNodes( )
                         .OfType<ClassDeclarationSyntax>( ) )
            {
                MergeClassDeclaration( classes, declaration );
            }
        }

        var bySimpleName = classes
            .Values.GroupBy( info => info.SimpleName, StringComparer.Ordinal )
            .ToDictionary( group => group.Key, group => group.ToArray( ), StringComparer.Ordinal );

        return classes
            .Values.Where( info => info.IsPublic && !info.IsAbstract && !info.IsStatic && HasTestMethods( info, bySimpleName, [] ) )
            .Select( info => info.FullName )
            .Order( StringComparer.Ordinal )
            .ToArray( );
    }

    private static void MergeClassDeclaration( Dictionary<string, ClassInfo> classes, ClassDeclarationSyntax declaration )
    {
        var fullName = FullClassName( declaration );
        if ( !classes.TryGetValue( fullName, out var info ) )
        {
            info = new ClassInfo( fullName, declaration.Identifier.Text );
            classes[fullName] = info;
        }

        info.IsPublic |= declaration.Modifiers.Any( SyntaxKind.PublicKeyword );
        info.IsAbstract |= declaration.Modifiers.Any( SyntaxKind.AbstractKeyword );
        info.IsStatic |= declaration.Modifiers.Any( SyntaxKind.StaticKeyword );
        info.HasDirectTestMethod |= declaration.Members
            .OfType<MethodDeclarationSyntax>( )
            .Any( HasTestAttribute );

        if ( declaration.BaseList is not null )
        {
            foreach ( var baseType in declaration.BaseList.Types )
            {
                info.BaseNames.Add( SimpleTypeName( baseType.Type ) );
            }
        }
    }

    private static bool HasTestMethods( ClassInfo info, Dictionary<string, ClassInfo[]> bySimpleName, HashSet<string> visited )
    {
        if ( info.HasDirectTestMethod )
        {
            return true;
        }

        if ( !visited.Add( info.FullName ) )
        {
            return false;
        }

        foreach ( var baseName in info.BaseNames )
        {
            if ( bySimpleName.TryGetValue( baseName, out var candidates ) &&
                 candidates.Any( candidate => HasTestMethods( candidate, bySimpleName, visited ) ) )
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasTestAttribute( MethodDeclarationSyntax method ) => method.AttributeLists
        .SelectMany( list => list.Attributes )
        .Select( attribute => SimpleTypeName( attribute.Name ) )
        .Any( name => TestAttributes.Contains( name ) );

    private static string FullClassName( ClassDeclarationSyntax declaration )
    {
        var types = new Stack<string>( );
        var namespaces = new Stack<string>( );
        for ( SyntaxNode? current = declaration; current is not null; current = current.Parent )
        {
            if ( current is TypeDeclarationSyntax type )
            {
                types.Push( type.Identifier.Text );
            }
            else if ( current is BaseNamespaceDeclarationSyntax space )
            {
                namespaces.Push( space.Name.ToString( ) );
            }
        }

        var typePath = string.Join( '+', types );
        if ( namespaces.Count == 0 )
        {
            return typePath;
        }

        return string.Join( '.', namespaces ) + "." + typePath;
    }

    private static string SimpleTypeName( TypeSyntax syntax ) => syntax switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.Text,
        GenericNameSyntax generic => generic.Identifier.Text,
        QualifiedNameSyntax qualified => SimpleTypeName( qualified.Right ),
        AliasQualifiedNameSyntax alias => SimpleTypeName( alias.Name ),
        _ => syntax.ToString( )
    };

    private sealed record ShardEntry( string Name, string Project, string Filter );

    private sealed class ClassInfo( string fullName, string simpleName )
    {
        public string FullName { get; } = fullName;

        public string SimpleName { get; } = simpleName;

        public bool IsPublic { get; set; }

        public bool IsAbstract { get; set; }

        public bool IsStatic { get; set; }

        public bool HasDirectTestMethod { get; set; }

        public HashSet<string> BaseNames { get; } = new( StringComparer.Ordinal );
    }

    private static class LocalNames
    {
        public const string AppJob = "app-tests";

        public const string ConfiguratorJob = "configurator-tests";

        public const string DotnetTestProjectPattern = @"dotnet test\s+(?<project>tests/[A-Za-z0-9._-]+)";

        public const string FilterKey = "filter:";

        public const string HeadlessJob = "headless-tests";

        public const string ProjectKey = "project:";

        public const string ProjectsKey = "projects:";

        public const string ShardKey = "- shard:";

        public const string TestProjectSuffix = ".Tests.csproj";
    }
}
