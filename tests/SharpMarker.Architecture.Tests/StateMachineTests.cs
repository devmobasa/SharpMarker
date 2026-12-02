namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Every state machine that a name can find is listed in <c>Baselines/state-machines.tsv</c>, and only the files listed there assign
/// it. A new machine fails here until it is listed, which makes its author decide whether it is a machine; a new writer
/// fails until the machine's writer list names it, which is a reason to route the change through the existing writer instead.
/// </summary>
public sealed class StateMachineTests
{
    private static IEnumerable<string> Projects => ArchitectureRules.AllowedReferences.Keys
        .Append( ProjectModel.DesktopPreview )
        .Append( ProjectModel.DesktopPreviewMac );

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

        Assert.Empty( unlisted );
    }

    // The baseline merges by union, so two branches that change one machine's row leave both rows behind.
    [Fact]
    public void EachTypeIsListedOnce( )
    {
        var repeated = StateMachineRules
            .Baseline( ProjectModel.RepositoryRoot( ) )
            .GroupBy( row => row.Name, StringComparer.Ordinal )
            .Where( group => group.Count( ) > 1 )
            .Select( group => group.Key );

        Assert.Empty( repeated );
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
            .Select( row => row.Name + "\t" + row.DeclaredIn );

        Assert.Empty( stale );
    }

    [Fact]
    public void OnlyTheListedWritersAssignAMachine( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var machines = StateMachineRules
            .Baseline( root )
            .Where( row => row.IsMachine )
            .ToDictionary( row => row.Name, StringComparer.Ordinal );

        var names = machines.Keys.ToHashSet( StringComparer.Ordinal );
        var outside = new List<string>( );
        foreach ( var project in Projects )
        {
            var compilation = ProjectModel.Load( root, project );
            var found = StateMachineRules
                .Assignments( root, project, compilation, names )
                .Where( assignment => !machines[assignment.Machine].Writers.Contains( assignment.File, StringComparer.Ordinal ) )
                .Select( assignment => assignment.Machine + "\t" + assignment.File );

            outside.AddRange( found );
        }

        Assert.Empty( outside.Distinct( StringComparer.Ordinal ) );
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

        var names = machines
            .Select( row => row.Name )
            .ToHashSet( StringComparer.Ordinal );

        var written = new HashSet<(string Machine, string File)>( );
        foreach ( var project in Projects )
        {
            var compilation = ProjectModel.Load( root, project );
            foreach ( var assignment in StateMachineRules.Assignments( root, project, compilation, names ) )
            {
                written.Add( (assignment.Machine, assignment.File) );
            }
        }

        var stale = machines
            .Where( row => written.Any( pair => pair.Machine == row.Name ) )
            .SelectMany( row => row.Writers.Select( writer => (Machine: row.Name, File: writer) ) )
            .Where( pair => !written.Contains( pair ) )
            .Select( pair => pair.Machine + "\t" + pair.File );

        Assert.Empty( stale );
    }

    [Fact]
    public void EveryListedWriterFileExists( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var missing = StateMachineRules
            .Baseline( root )
            .Where( row => row.IsMachine )
            .SelectMany( row => row.Writers )
            .Where( writer => !File.Exists( Path.Combine( root, writer ) ) );

        Assert.Empty( missing );
    }

    private static HashSet<string> ListedNames( string root ) => StateMachineRules
        .Baseline( root )
        .Select( row => row.Name )
        .ToHashSet( StringComparer.Ordinal );

    private static bool IsDeclaredWhereListed( Dictionary<string, string> declared, StateMachineRules.Row row ) =>
        declared.TryGetValue( row.Name, out var file ) && file == row.DeclaredIn;
}
