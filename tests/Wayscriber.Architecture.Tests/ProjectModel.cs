using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Wayscriber.Architecture.Tests;

/// <summary>
/// Rebuilds a production project's semantic model from the compiler arguments that its last build recorded.
/// The arguments carry the real sources, the formatted generator output, the language options and the reference assemblies,
/// so the architecture rules bind exactly what csc compiled.
/// </summary>
internal static class ProjectModel
{
    public const string SolutionFile = "Wayscriber.slnx";

    internal const string Desktop = "Desktop";

    internal const string AppMac = "App.Mac";

    internal const string AppWindows = "App.Windows";

    internal const string WindowsLauncher = "WindowsLauncher";

    private static readonly ConcurrentDictionary<(string Root, string ProjectPath), Lazy<CSharpCompilation>> LoadedCompilations = new( );

    private static readonly ConcurrentDictionary<(string Path, MetadataReferenceProperties Props), MetadataReference> LoadedReferences = new( );

    private static readonly Lazy<string[]> CachedTrustedPlatformAssemblyPaths = new( LoadTrustedPlatformAssemblyPaths,
        LazyThreadSafetyMode.ExecutionAndPublication );

    private static readonly Lazy<MetadataReference[]> CachedTrustedPlatformReferences = new( LoadTrustedPlatformReferences,
        LazyThreadSafetyMode.ExecutionAndPublication );

    private static readonly Lazy<string[]> CachedTrackedPaths = new( LoadTrackedPaths, LazyThreadSafetyMode.ExecutionAndPublication );

    public static MetadataReference[] TrustedPlatformReferences => CachedTrustedPlatformReferences.Value;

    public static MetadataReference Reference( string path, MetadataReferenceProperties properties = default ) =>
        LoadedReferences.GetOrAdd( (Path.GetFullPath( path ), properties), static key => MetadataReference.CreateFromFile( key.Path, key.Props ) );

    public static MetadataReference[] TrustedPlatformReferencesWith( params string[] extraPaths )
    {
        var seen = new HashSet<string>( CachedTrustedPlatformAssemblyPaths.Value, StringComparer.Ordinal );
        var result = new List<MetadataReference>( CachedTrustedPlatformReferences.Value );
        foreach ( var path in extraPaths )
        {
            var full = Path.GetFullPath( path );
            if ( seen.Add( full ) )
            {
                result.Add( Reference( full ) );
            }
        }

        return result.ToArray( );
    }

    public static string Configuration => typeof( ProjectModel ).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>( )!.Configuration;

    public static string RepositoryRoot( )
    {
        for ( var current = new DirectoryInfo( AppContext.BaseDirectory ); current is not null; current = current.Parent )
        {
            if ( File.Exists( Path.Combine( current.FullName, SolutionFile ) ) )
            {
                return current.FullName;
            }
        }

        throw new DirectoryNotFoundException( "Run architecture checks in the repository checkout." );
    }

    public static string ProjectDirectory( string root, string project ) => Path.Combine( root, "src", "Wayscriber." + project );

    public static string[] RecordedArguments( string root, string project )
    {
        var directory = ProjectDirectory( root, project );
        var framework = project == AppWindows ? "net11.0-windows10.0.19041.0" : "net11.0";
        var path = Path.Combine( directory, "obj", Configuration, framework, "Wayscriber." + project + ".CompilerArguments.rsp" );
        if ( !File.Exists( path ) )
        {
            throw new InvalidOperationException( $"{project}: build the solution in {Configuration} first; {path} is missing." );
        }

        return File.ReadAllLines( path );
    }

    public static CSharpCompilation Load( string root, string project )
    {
        var normalizedRoot = Path.GetFullPath( root );
        var projectPath = ProjectDirectory( normalizedRoot, project );
        var key = (normalizedRoot, projectPath);
        var lazy = LoadedCompilations.GetOrAdd( key, CreateLazyCompilation, project );

        try
        {
            return lazy.Value;
        }
        catch
        {
            LoadedCompilations.TryRemove( KeyValuePair.Create( key, lazy ) );

            throw;
        }
    }

    private static Lazy<CSharpCompilation> CreateLazyCompilation( (string Root, string ProjectPath) entry, string name ) =>
        new( ( ) => LoadUncached( entry.Root, name ), LazyThreadSafetyMode.ExecutionAndPublication );

    public static CSharpCompilation LoadUncached( string root, string project )
    {
        var directory = ProjectDirectory( root, project );
        var compilation = Create( project, directory, RecordedArguments( root, project ) );

        var compiled = compilation
            .SyntaxTrees.Select( tree => tree.FilePath )
            .ToHashSet( StringComparer.Ordinal );

        var missing = HandwrittenSources( directory )
            .Where( path => !compiled.Contains( path ) )
            .ToArray( );

        if ( missing.Length > 0 )
        {
            throw new InvalidOperationException( $"{project}: the recorded compiler arguments are stale; rebuild before the architecture tests. " +
                                                 $"Missing: {string.Join( ", ", missing )}" );
        }

        return compilation;
    }

    public static CSharpCompilation Create( string project, string directory, IReadOnlyList<string> arguments )
    {
        var parsed = CSharpCommandLineParser.Default.Parse( arguments, directory, sdkDirectory: null );
        RequireNoErrors( project, parsed.Errors );

        // Generator output is already a plain source here: the build compiles its formatted copy from obj and drops those generators.
        var sourceFiles = parsed.SourceFiles;
        var trees = new SyntaxTree[sourceFiles.Length];
        Parallel.For( 0, sourceFiles.Length, index =>
        {
            var source = sourceFiles[index];
            trees[index] = CSharpSyntaxTree.ParseText( File.ReadAllText( source.Path ), parsed.ParseOptions, source.Path );
        } );

        var references = parsed.MetadataReferences.Select( reference =>
            Reference( Path.GetFullPath( reference.Reference, directory ), reference.Properties ) );

        var compilation = CSharpCompilation.Create( parsed.CompilationName, trees, references, parsed.CompilationOptions );

        RequireNoErrors( project, compilation.GetDiagnostics( ) );

        return compilation;
    }

    public static bool IsHandwritten( string directory, string path )
    {
        var relative = Path.GetRelativePath( directory, path );

        return !relative.StartsWith( "..", StringComparison.Ordinal ) &&
               !relative
                   .Split( Path.DirectorySeparatorChar )
                   .Any( part => part is "bin" or "obj" );
    }

    private static IEnumerable<string> HandwrittenSources( string directory ) => Directory
        .EnumerateFiles( directory, "*.cs", SearchOption.AllDirectories )
        .Where( path => IsHandwritten( directory, path ) );

    // Warnings promoted by /warnaserror do not weaken binding; the build's analyzer configuration already decides them.
    private static void RequireNoErrors( string project, IEnumerable<Diagnostic> diagnostics )
    {
        var errors = diagnostics
            .Where( diagnostic => diagnostic is { Severity: DiagnosticSeverity.Error, IsWarningAsError: false } )
            .ToArray( );

        if ( errors.Length > 0 )
        {
            var first = string.Join( Environment.NewLine, errors.Take( 5 ) );

            throw new InvalidOperationException( $"{project}: the architecture model has {errors.Length} compile errors:{Environment.NewLine}{first}" );
        }
    }

    /// <summary>Every path that Git tracks in the checkout, relative to its root, with forward slashes.</summary>
    public static string[] TrackedPaths( ) => CachedTrackedPaths.Value;

    private static string[] LoadTrustedPlatformAssemblyPaths( ) => (( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!)
        .Split( Path.PathSeparator )
        .Select( Path.GetFullPath )
        .ToArray( );

    private static MetadataReference[] LoadTrustedPlatformReferences( ) => CachedTrustedPlatformAssemblyPaths.Value
        .Select( path => Reference( path ) )
        .ToArray( );

    private static string[] LoadTrackedPaths( )
    {
        var info = new ProcessStartInfo( "git" )
        {
            WorkingDirectory = RepositoryRoot( ),
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        info.ArgumentList.Add( "ls-files" );
        info.ArgumentList.Add( "-z" );

        using var git = Process.Start( info );
        if ( git is null )
        {
            throw new InvalidOperationException( "git is required to list tracked files." );
        }

        var tracked = git
            .StandardOutput.ReadToEnd( )
            .Split( '\0', StringSplitOptions.RemoveEmptyEntries );

        git.WaitForExit( );

        Assert.Equal( 0, git.ExitCode );

        return tracked;
    }
}
