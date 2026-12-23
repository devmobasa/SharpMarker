using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// The macOS and Windows lanes are required, so the only tests they may leave out are the ones tests/known-failures.md lists. The list
/// and the category traits name the same tests, and the list may not grow unnoticed.
/// </summary>
public sealed class KnownFailureTests
{
    [Theory]
    [InlineData( "macOS", LocalNames.MacCategory, LocalNames.MacLimit )]
    [InlineData( "Windows", LocalNames.WindowsCategory, LocalNames.WindowsLimit )]
    public void TheListAndTheTraitsNameTheSameTests( string system, string category, int limit )
    {
        var root = ProjectModel.RepositoryRoot( );
        var rows = Rows( root, system, category );
        var traits = Traits( root, category );

        var untagged = rows
            .Where( row => !row.SkipsAtRunTime )
            .Select( row => row.Test )
            .Except( traits );

        Assert.Empty( untagged );
        Assert.Empty( traits.Except( rows.Select( row => row.Test ) ) );
        Assert.True( rows.Length <= limit,
            $"{rows.Length} known {system} failures are listed, more than the {limit} allowed. Fix the test, or raise the limit in its own reviewed change." );
    }

    [Theory]
    [InlineData( "macos", LocalNames.MacCategory )]
    [InlineData( "windows-lane", LocalNames.WindowsCategory )]
    public void TheLaneIsRequiredAndOnlyItsKnownFailuresAreNot( string job, string category )
    {
        var lane = Job( ProjectModel.RepositoryRoot( ), job );
        var steps = lane.Split( "\n      - " );
        var required = Assert.Single( steps, step => step.StartsWith( "name: Tests\n", StringComparison.Ordinal ) );
        var known = Assert.Single( steps, step => step.Contains( $"'Category={category}&", StringComparison.Ordinal ) );

        Assert.DoesNotContain( "\n    continue-on-error:", lane, StringComparison.Ordinal );
        Assert.DoesNotContain( "advisory", lane, StringComparison.OrdinalIgnoreCase );
        Assert.Contains( $"Category!={category}'", required, StringComparison.Ordinal );
        Assert.DoesNotContain( LocalNames.Advisory, required, StringComparison.Ordinal );
        Assert.Contains( LocalNames.Advisory, known, StringComparison.Ordinal );
    }

    /// <summary>One job of validate.yml, from its key to the next one.</summary>
    private static string Job( string root, string name )
    {
        var lines = File.ReadAllLines( Path.Combine( root, ".github", "workflows", "validate.yml" ) );
        var start = Array.IndexOf( lines, $"  {name}:" );
        Assert.True( start >= 0, $"validate.yml has no job {name}." );

        var body = lines
            .Skip( start + 1 )
            .TakeWhile( line => line.Length == 0 || line.StartsWith( "   ", StringComparison.Ordinal ) );

        return "\n" + string.Join( '\n', body ) + "\n";
    }

    private static Row[] Rows( string root, string system, string category )
    {
        var rows = File
            .ReadLines( Path.Combine( root, "tests", "known-failures.md" ) )
            .SkipWhile( line => line != $"## {system} (`{category}`)" )
            .Skip( 1 )
            .TakeWhile( line => !line.StartsWith( "## ", StringComparison.Ordinal ) )
            .Where( line => line.StartsWith( "| ", StringComparison.Ordinal ) )
            .Skip( LocalNames.HeaderLines )
            .Select( ReadRow )
            .ToArray( );

        Assert.NotEmpty( rows );

        return rows;
    }

    private static Row ReadRow( string line )
    {
        var cells = line.Split( " | " );

        return new( $"{cells[1]}.{cells[2]}", line.Contains( LocalNames.RunTimeSkip, StringComparison.Ordinal ) );
    }

    private static HashSet<string> Traits( string root, string category )
    {
        var tests = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var path in TestSources( root ) )
        {
            var text = File.ReadAllText( path );
            if ( !text.Contains( $"\"{category}\"", StringComparison.Ordinal ) )
            {
                continue;
            }

            var tagged = CSharpSyntaxTree
                .ParseText( text )
                .GetRoot( )
                .DescendantNodes( )
                .OfType<MemberDeclarationSyntax>( )
                .Where( member => HasCategory( member, category ) )
                .Select( TestName );

            tests.UnionWith( tagged );
        }

        return tests;
    }

    private static IEnumerable<string> TestSources( string root ) => new[] { "tests", "spikes" }
        .SelectMany( folder => Directory.EnumerateFiles( Path.Combine( root, folder ), "*Tests*.cs", SearchOption.AllDirectories ) )
        .Concat( Directory.EnumerateFiles( Path.Combine( root, "tests" ), "*Measurements.cs", SearchOption.AllDirectories ) )
        .Where( path => !path.Contains( $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal ) );

    private static bool HasCategory( MemberDeclarationSyntax member, string category ) => member.AttributeLists
        .SelectMany( list => list.Attributes )
        .Any( attribute => attribute.ArgumentList?.Arguments is [_, var value] && value.Expression.ToString( ) == $"\"{category}\"" );

    private static string TestName( MemberDeclarationSyntax member ) => member switch
    {
        MethodDeclarationSyntax { Parent: TypeDeclarationSyntax type } method => $"{type.Identifier.Text}.{method.Identifier.Text}",
        TypeDeclarationSyntax type => $"{type.Identifier.Text}.(whole class)",
        _ => throw new InvalidOperationException( $"A category sits on neither a test nor a class: {member}" )
    };

    private sealed record Row( string Test, bool SkipsAtRunTime );

    private static class LocalNames
    {
        public const string MacCategory = "MacKnownFailure";

        public const string WindowsCategory = "WindowsKnownFailure";

        public const string Advisory = "continue-on-error: true";

        /// <summary>A theory that fails only on some rows skips those rows itself, so it carries no trait.</summary>
        public const string RunTimeSkip = "at run time on";

        public const int HeaderLines = 2;

        // The rows listed today. Lower a limit when a row goes.
        public const int MacLimit = 64;

        public const int WindowsLimit = 93;
    }
}
