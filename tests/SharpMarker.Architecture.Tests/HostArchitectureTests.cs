using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SharpMarker.Architecture.Tests;

/// <summary>The rules of <see cref="HostRules"/> hold in the macOS and Windows hosts, except for what the shrinking baseline lists.</summary>
public sealed class HostArchitectureTests
{
    [Fact]
    public void HostsReferenceOnlyTheirLayers( )
    {
        var root = ProjectModel.RepositoryRoot( );
        foreach ( var host in HostRules.Hosts.Keys )
        {
            var project = XDocument.Load( Path.Combine( ProjectModel.ProjectDirectory( root, host ), $"SharpMarker.{host}.csproj" ) );
            var declared = project
                .Descendants( "ProjectReference" )
                .Select( reference => Path.GetFileNameWithoutExtension( (( string ) reference.Attribute( "Include" )!).Replace( '\\', '/' ) ) );

            Assert.Empty( HostRules.ReferenceViolations( host, declared ) );
        }
    }

    [Fact]
    public void HostsShowTheirInternalsOnlyToTheirUsers( )
    {
        var root = ProjectModel.RepositoryRoot( );
        foreach ( var host in HostRules.Hosts.Keys )
        {
            var grants = ProjectModel
                .Load( root, host )
                .Assembly.GetAttributes( )
                .Where( attribute => attribute.AttributeClass?.Name == "InternalsVisibleToAttribute" )
                .Select( attribute => ( string ) attribute.ConstructorArguments[0].Value! )
                .ToArray( );

            Assert.NotEmpty( grants );
            Assert.Empty( HostRules.GrantViolations( host, grants ) );
        }
    }

    // A failure names the rows to remove or lower, and the rows that a new use would need. A new use is a reason to fix it, not to list it.
    [Fact]
    public void HostsKeepTheRulesOfTheAppExceptForWhatTheBaselineLists( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var found = Findings( root ).ToArray( );
        var listed = HostRules.Baseline( root );

        var added = found.Except( listed ).Select( finding => $"found: {finding}" );
        var stale = listed.Except( found ).Select( finding => $"listed: {finding}" );
        var differences = string.Join( Environment.NewLine, added.Concat( stale ) );

        Assert.True( differences.Length == 0, differences );
    }

    [Theory]
    [InlineData( "class C { void M( ) => System.Console.Error.WriteLine( ); }", "writes to standard error" )]
    [InlineData( "class C { object M( ) => System.DateTime.UtcNow; }", "reads System.DateTime.UtcNow" )]
    [InlineData( "class C { object M( ) => System.Threading.Tasks.Task.Delay( 5 ); }", "waits on the system clock with Task.Delay" )]
    [InlineData( "class C { object M( ) => new System.Diagnostics.Process( ); }", "uses System.Diagnostics.Process" )]
    public void AFileThatBreaksARuleIsFound( string source, string rule )
    {
        var tree = CSharpSyntaxTree.ParseText( source, path: "Probe.cs", cancellationToken: TestContext.Current.CancellationToken );
        var references = ProjectModel.Load( ProjectModel.RepositoryRoot( ), ProjectModel.WindowsLauncher ).References;
        var compilation = CSharpCompilation.Create( "Probe", [tree], references );

        var found = HostRules.SourceFindings( ProjectModel.WindowsLauncher, compilation, tree, "src/SharpMarker.WindowsLauncher/Probe.cs" );

        Assert.Equal( new HostRules.Finding( "src/SharpMarker.WindowsLauncher/Probe.cs", rule, 1 ), Assert.Single( found ) );
    }

    [Fact]
    public void AProjectOutsideAHostsLayersIsRefused( )
    {
        Assert.Empty( HostRules.ReferenceViolations( ProjectModel.AppWindows, ["SharpMarker.Desktop", "Avalonia"] ) );
        Assert.Equal( ["App.Windows must not reference SharpMarker.App"], HostRules.ReferenceViolations( ProjectModel.AppWindows, ["SharpMarker.App"] ) );
        Assert.Equal( ["WindowsLauncher must not show its internals to SharpMarker.App"],
            HostRules.GrantViolations( ProjectModel.WindowsLauncher, ["SharpMarker.App"] ) );
    }

    private static IEnumerable<HostRules.Finding> Findings( string root )
    {
        foreach ( var host in HostRules.Hosts.Keys )
        {
            var directory = ProjectModel.ProjectDirectory( root, host );
            var compilation = ProjectModel.Load( root, host );
            foreach ( var tree in compilation.SyntaxTrees.Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) ) )
            {
                var path = Path
                    .GetRelativePath( root, tree.FilePath )
                    .Replace( '\\', '/' );

                foreach ( var finding in HostRules.SourceFindings( host, compilation, tree, path ) )
                {
                    yield return finding;
                }
            }
        }
    }
}
