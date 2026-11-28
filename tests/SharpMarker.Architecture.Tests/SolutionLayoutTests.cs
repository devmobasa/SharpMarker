using System.Diagnostics;
using System.Xml.Linq;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// The solution lists every tracked project, and each project sits in the solution folder named after its top-level directory,
/// so the IDE tree matches the disk.
/// </summary>
public sealed class SolutionLayoutTests
{
    [Fact]
    public void EveryTrackedProjectIsInTheSolution( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var tracked = TrackedProjects( root );

        var listed = SolutionProjects( root )
            .Select( project => project.Path )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        Assert.Equal( tracked, listed );
    }

    [Fact]
    public void EachProjectSitsInTheFolderOfItsTopLevelDirectory( )
    {
        var misplaced = SolutionProjects( ProjectModel.RepositoryRoot( ) )
            .Where( project => project.Folder != ExpectedFolder( project.Path ) )
            .Select( project => $"{project.Path} is in '{project.Folder}', expected '{ExpectedFolder( project.Path )}'" )
            .ToArray( );

        Assert.Empty( misplaced );
    }

    private static string ExpectedFolder( string path ) => "/" + path.Split( '/' )[0] + "/";

    private static IEnumerable<(string Path, string Folder)> SolutionProjects( string root )
    {
        var solution = XDocument.Load( Path.Combine( root, ProjectModel.SolutionFile ) );

        return solution
            .Descendants( "Project" )
            .Select( project => (( string ) project.Attribute( "Path" )!, ( string? ) project.Parent?.Attribute( "Name" ) ?? "/") );
    }

    private static string[] TrackedProjects( string root )
    {
        var info = new ProcessStartInfo( "git" )
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach ( var argument in new[] { "ls-files", "-z", "--", "*.csproj" } )
        {
            info.ArgumentList.Add( argument );
        }

        using var git = Process.Start( info );
        if ( git is null )
        {
            throw new InvalidOperationException( "git is required to list tracked files." );
        }

        var tracked = git
            .StandardOutput.ReadToEnd( )
            .Split( '\0', StringSplitOptions.RemoveEmptyEntries )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        git.WaitForExit( );

        Assert.Equal( 0, git.ExitCode );

        return tracked;
    }
}
