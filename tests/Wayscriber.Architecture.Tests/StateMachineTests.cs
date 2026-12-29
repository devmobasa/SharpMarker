using System.Collections.Concurrent;

namespace Wayscriber.Architecture.Tests;

/// <summary>
/// Every state machine that a name can find is listed in <c>Baselines/state-machines.tsv</c>, and only the files listed there assign
/// it. A new machine fails here until it is listed, which makes its author decide whether it is a machine; a new writer
/// fails until the machine's writer list names it, which is a reason to route the change through the existing writer instead.
/// </summary>
public sealed class StateMachineTests
{
    private static readonly Lazy<StateMachineRules.Assignment[]> ListedAssignments = new( LoadAssignments, LazyThreadSafetyMode.ExecutionAndPublication );

    private static IEnumerable<string> Projects => ArchitectureRules.AllowedReferences.Keys
        .Append( ProjectModel.Desktop )
        .Append( ProjectModel.AppMac );

    [Fact]
    public void EveryStateShapedTypeHeldByAFieldIsListed( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var listed = ListedNames( root );
        var unlisted = new List<string>( );
        foreach ( var project in Projects )
        {
            var compilation = ProjectModel.Load( root, project );
            var found = StateMachineRules
                .Machines( root, project, compilation )
                .Where( machine => !listed.Contains( machine.Name ) )
                .Select( machine => machine.Name + "\t" + machine.DeclaredIn );

            unlisted.AddRange( found );
        }

        const string advice = "Every state-shaped enum or abstract type held by a field or returned by a static After must be listed in " +
                              StateMachineRules.BaselinePath + ". Add a row naming its declaring file and writer file (or '" +
                              StateMachineRules.NotAMachine + "'), rebuild Wayscriber.slnx -c Release, and re-run Wayscriber.Architecture.Tests.";

        Assert.True( unlisted.Count == 0, string.Join( Environment.NewLine, unlisted.Append( advice ) ) );
    }

    // The baseline merges by union, so two branches that change one machine's row leave both rows behind.
    [Fact]
    public void EachTypeIsListedOnce( )
    {
        var repeated = StateMachineRules
            .Baseline( ProjectModel.RepositoryRoot( ) )
            .GroupBy( row => row.Name, StringComparer.Ordinal )
            .Where( group => group.Count( ) > 1 )
            .Select( group => group.Key )
            .ToArray( );

        const string advice = "Each type may appear only once in " + StateMachineRules.BaselinePath +
                              ". Merge or remove the duplicate row and re-run Wayscriber.Architecture.Tests.";

        Assert.True( repeated.Length == 0, string.Join( Environment.NewLine, repeated.Append( advice ) ) );
    }

    [Fact]
    public void EveryListedTypeIsDeclaredInTheFileItsRowNames( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var declared = new Dictionary<string, string>( StringComparer.Ordinal );
        foreach ( var project in Projects )
        {
            var compilation = ProjectModel.Load( root, project );
            foreach ( var (name, file) in StateMachineRules.Declared( root, project, compilation ) )
            {
                declared.TryAdd( name, file );
            }
        }

        var stale = StateMachineRules
            .Baseline( root )
            .Where( row => !IsDeclaredWhereListed( declared, row ) )
            .Select( row => row.Name + "\t" + row.DeclaredIn )
            .ToArray( );

        const string advice = "Each row in " + StateMachineRules.BaselinePath +
                              " must name the file declaring that type. Update the declaring file path or remove the stale row, " +
                              "then rebuild Wayscriber.slnx -c Release.";

        Assert.True( stale.Length == 0, string.Join( Environment.NewLine, stale.Append( advice ) ) );
    }

    [Fact]
    public void OnlyTheListedWritersAssignAMachine( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var machines = StateMachineRules
            .Baseline( root )
            .Where( row => row.IsMachine )
            .ToDictionary( row => row.Name, StringComparer.Ordinal );

        var outside = ListedAssignments.Value
            .Where( assignment => !machines[assignment.Machine].Writers.Contains( assignment.File, StringComparer.Ordinal ) )
            .Select( assignment => assignment.Machine + "\t" + assignment.File )
            .Distinct( StringComparer.Ordinal )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        const string advice = "Only the writer files listed in " + StateMachineRules.BaselinePath +
                              " may assign a state machine. Route the write through the existing writer or update the writer column, " +
                              "then rebuild Wayscriber.slnx -c Release.";

        Assert.True( outside.Length == 0, string.Join( Environment.NewLine, outside.Append( advice ) ) );
    }

    // The baseline merges by union, so a writer one branch removed can come back with another branch's line; it must still write.
    [Fact]
    public void EveryListedWriterStillAssignsItsMachine( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var machines = StateMachineRules
            .Baseline( root )
            .Where( row => row.IsMachine )
            .ToArray( );

        var written = ListedAssignments.Value
            .Select( assignment => (assignment.Machine, assignment.File) )
            .ToHashSet( );

        var stale = machines
            .Where( row => written.Any( pair => pair.Machine == row.Name ) )
            .SelectMany( row => row.Writers.Select( writer => (Machine: row.Name, File: writer) ) )
            .Where( pair => !written.Contains( pair ) )
            .Select( pair => pair.Machine + "\t" + pair.File )
            .ToArray( );

        const string advice = "Every listed writer in " + StateMachineRules.BaselinePath +
                              " must still assign its state machine. Remove unused writer paths from " + StateMachineRules.BaselinePath + ".";

        Assert.True( stale.Length == 0, string.Join( Environment.NewLine, stale.Append( advice ) ) );
    }

    [Fact]
    public void EveryListedWriterFileExists( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var missing = StateMachineRules
            .Baseline( root )
            .Where( row => row.IsMachine )
            .SelectMany( row => row.Writers )
            .Where( writer => !File.Exists( Path.Combine( root, writer ) ) )
            .ToArray( );

        const string advice = "Every writer path in " + StateMachineRules.BaselinePath +
                              " must exist on disk. Update moved paths or remove deleted files from " + StateMachineRules.BaselinePath + ".";

        Assert.True( missing.Length == 0, string.Join( Environment.NewLine, missing.Append( advice ) ) );
    }

    private static StateMachineRules.Assignment[] LoadAssignments( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var names = StateMachineRules
            .Baseline( root )
            .Where( row => row.IsMachine )
            .Select( row => row.Name )
            .ToHashSet( StringComparer.Ordinal );

        var work = new ConcurrentBag<(Microsoft.CodeAnalysis.CSharp.CSharpCompilation Compilation, Microsoft.CodeAnalysis.SyntaxTree Tree)>( );
        Parallel.ForEach( Projects, project =>
        {
            var directory = ProjectModel.ProjectDirectory( root, project );
            var compilation = ProjectModel.Load( root, project );
            foreach ( var tree in compilation.SyntaxTrees.Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) ) )
            {
                work.Add( (compilation, tree) );
            }
        } );

        var assignments = new ConcurrentBag<StateMachineRules.Assignment>( );
        Parallel.ForEach( work, item =>
        {
            foreach ( var assignment in StateMachineRules.AssignmentsInTree( root, item.Compilation, item.Tree, names ) )
            {
                assignments.Add( assignment );
            }
        } );

        return assignments.ToArray( );
    }

    private static HashSet<string> ListedNames( string root ) => StateMachineRules
        .Baseline( root )
        .Select( row => row.Name )
        .ToHashSet( StringComparer.Ordinal );

    private static bool IsDeclaredWhereListed( Dictionary<string, string> declared, StateMachineRules.Row row ) =>
        declared.TryGetValue( row.Name, out var file ) && file == row.DeclaredIn;
}
