
namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Build output, caches and failed-snapshot files stay out of the repository, and every tracked path can be checked out on Windows.
/// A merge can bring such a file in unseen, so the whole tree is checked, not one commit.
/// </summary>
public sealed class TrackedPathTests
{
    private static readonly string[] OutputSegments = ["bin", "obj", ".cache", ".local", ".nuget"];

    private static readonly string[] ReservedWindowsNames =
    [
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    ];

    private const string RefusedWindowsCharacters = "<>:\"|?*\\";

    private const string ReceivedSnapshotMarker = ".received.";

    [Fact]
    public void NoBuildOutputCacheOrReceivedSnapshotIsTracked( )
    {
        var offenders = ProjectModel.TrackedPaths( )
            .Where( IsOutputOrCache )
            .ToArray( );

        Assert.Empty( offenders );
    }

    [Fact]
    public void EveryTrackedPathCanBeCheckedOutOnWindows( )
    {
        var paths = ProjectModel.TrackedPaths( );
        var refused = paths
            .Where( HasRefusedWindowsSegment )
            .ToArray( );

        var clashes = paths
            .GroupBy( path => path, StringComparer.OrdinalIgnoreCase )
            .Where( group => group.Count( ) > 1 )
            .Select( group => string.Join( " | ", group ) )
            .ToArray( );

        Assert.Empty( refused );
        Assert.Empty( clashes );
    }

    [Theory]
    [InlineData( "tests/SharpMarker.Configurator.Tests/Settings/Text/Golden.received.txt", true )]
    [InlineData( "tests/SharpMarker.Desktop.Tests/.nuget/NuGet/NuGet.Config", true )]
    [InlineData( "src/SharpMarker.App/obj/project.assets.json", true )]
    [InlineData( "tests/SharpMarker.Configurator.Tests/Settings/Text/Golden.verified.txt", false )]
    [InlineData( "src/SharpMarker.Interaction/Binding/Binder.cs", false )]
    public void TheOutputRuleMatchesWhatItNames( string path, bool expected )
    {
        Assert.Equal( expected, IsOutputOrCache( path ) );
    }

    [Theory]
    [InlineData( "docs/a:b.md", true )]
    [InlineData( "docs/aux.md", true )]
    [InlineData( "docs/Com1", true )]
    [InlineData( "docs/name.", true )]
    [InlineData( "docs/name ", true )]
    [InlineData( "docs/auxiliary.md", false )]
    [InlineData( "docs/state-machines/README.md", false )]
    public void TheWindowsRuleMatchesWhatItNames( string path, bool expected )
    {
        Assert.Equal( expected, HasRefusedWindowsSegment( path ) );
    }

    private static bool IsOutputOrCache( string path )
    {
        if ( Path.GetFileName( path ).Contains( ReceivedSnapshotMarker, StringComparison.Ordinal ) )
        {
            return true;
        }

        return path
            .Split( '/' )
            .SkipLast( 1 )
            .Any( segment => OutputSegments.Contains( segment, StringComparer.Ordinal ) );
    }

    private static bool HasRefusedWindowsSegment( string path ) => path.Split( '/' ).Any( IsRefusedOnWindows );

    private static bool IsRefusedOnWindows( string segment )
    {
        if ( segment.Any( character => character < ' ' || RefusedWindowsCharacters.Contains( character, StringComparison.Ordinal ) ) )
        {
            return true;
        }

        if ( segment.EndsWith( '.' ) || segment.EndsWith( ' ' ) )
        {
            return true;
        }

        var stem = segment.Split( '.' )[0];

        return ReservedWindowsNames.Contains( stem, StringComparer.OrdinalIgnoreCase );
    }
}
