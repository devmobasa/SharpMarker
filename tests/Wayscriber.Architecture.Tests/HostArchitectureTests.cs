using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Wayscriber.Architecture.Tests;

/// <summary>The rules of <see cref="HostRules"/> hold in the macOS and Windows hosts, except for what the shrinking baseline lists.</summary>
public sealed class HostArchitectureTests
{
    [Fact]
    public void HostsReferenceOnlyTheirLayers( )
    {
        var root = ProjectModel.RepositoryRoot( );
        foreach ( var host in HostRules.Hosts.Keys )
        {
            var project = XDocument.Load( Path.Combine( ProjectModel.ProjectDirectory( root, host ), $"Wayscriber.{host}.csproj" ) );
            var declared = project
                .Descendants( "ProjectReference" )
                .Select( reference => Path.GetFileNameWithoutExtension( (( string ) reference.Attribute( "Include" )!).Replace( '\\', '/' ) ) );

            var violations = HostRules.ReferenceViolations( host, declared ).ToArray( );
            const string advice = "Each host project may reference only the layers listed in HostRules.Hosts " +
                                  "(tests/Wayscriber.Architecture.Tests/HostRules.cs). Remove the disallowed ProjectReference from the host .csproj " +
                                  "and rebuild Wayscriber.slnx -c Release.";

            Assert.True( violations.Length == 0, string.Join( Environment.NewLine, violations.Append( advice ) ) );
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
            var violations = HostRules.GrantViolations( host, grants ).ToArray( );
            const string advice = "Host assemblies may grant InternalsVisibleTo only to the assemblies listed in HostRules.Hosts " +
                                  "(tests/Wayscriber.Architecture.Tests/HostRules.cs). Remove the extra grant and rebuild Wayscriber.slnx -c Release.";

            Assert.True( violations.Length == 0, string.Join( Environment.NewLine, violations.Append( advice ) ) );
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
        var differences = added.Concat( stale ).ToArray( );
        const string advice = "Host projects follow App layer rules and report failures without Console.Error; existing findings in " +
                              HostRules.BaselineFile + " may only shrink. Fix any 'found:' violation or remove/lower any stale 'listed:' row in " +
                              HostRules.BaselineFile + ", rebuild Wayscriber.slnx -c Release, and re-run Wayscriber.Architecture.Tests.";

        Assert.True( differences.Length == 0, string.Join( Environment.NewLine, differences.Append( advice ) ) );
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

        var found = HostRules.SourceFindings( ProjectModel.WindowsLauncher, compilation, tree, "src/Wayscriber.WindowsLauncher/Probe.cs" );

        Assert.Equal( new HostRules.Finding( "src/Wayscriber.WindowsLauncher/Probe.cs", rule, 1 ), Assert.Single( found ) );
    }

    [Fact]
    public void AProjectOutsideAHostsLayersIsRefused( )
    {
        Assert.Empty( HostRules.ReferenceViolations( ProjectModel.AppWindows, ["Wayscriber.Desktop", "Avalonia"] ) );
        Assert.Equal( ["App.Windows must not reference Wayscriber.App"], HostRules.ReferenceViolations( ProjectModel.AppWindows, ["Wayscriber.App"] ) );
        Assert.Equal( ["WindowsLauncher must not show its internals to Wayscriber.App"],
            HostRules.GrantViolations( ProjectModel.WindowsLauncher, ["Wayscriber.App"] ) );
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
