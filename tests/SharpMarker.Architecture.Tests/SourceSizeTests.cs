using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SharpMarker.Architecture.Tests;

/// <summary>A small file cannot hide an unbounded class spread across partials.</summary>
public sealed class SourceSizeTests
{
    private static readonly Lazy<SourceSizeRules.ClassSize[]> Actual = new( LoadClasses );

    [Fact]
    public void HandwrittenCSharpFilesHaveAtMostFiveHundredLines( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var oversized = SourceSizeRules.Files( root )
            .Select( path => (Path: path, Lines: SourceSizeRules.LineCount( File.ReadAllText( Path.Combine( root, path ) ) )) )
            .Where( file => file.Lines > SourceSizeRules.FileLines )
            .Select( file => $"{file.Path}: {file.Lines} lines" )
            .ToArray( );

        Assert.True( oversized.Length == 0, string.Join( Environment.NewLine, oversized ) );
    }

    [Fact]
    public void ClassesStayWithinTheirBudgetOrTheirShrinkingBaseline( )
    {
        var baseline = SourceSizeRules.ReadBaseline( ProjectModel.RepositoryRoot( ) );
        var unlisted = SourceSizeRules.Unlisted( Actual.Value, baseline );

        Assert.True( unlisted.Length == 0, string.Join( Environment.NewLine, unlisted.Select( size => size.ToString( ) ) ) );
    }

    [Fact]
    public void RemovedOrSmallerClassOffendersLeaveOrLowerTheirBaseline( )
    {
        var baseline = SourceSizeRules.ReadBaseline( ProjectModel.RepositoryRoot( ) );
        var stale = SourceSizeRules.Stale( Actual.Value, baseline );

        var unique = baseline
            .Select( size => size.Name )
            .Distinct( StringComparer.Ordinal )
            .Count( );

        Assert.Equal( baseline.Length, unique );
        Assert.True( stale.Length == 0, string.Join( Environment.NewLine, stale.Select( size => size.ToString( ) ) ) );
    }

    [Theory]
    [InlineData( "src/One/Value.cs", true )]
    [InlineData( "tests/One/Value.cs", true )]
    [InlineData( "tools/One/Value.cs", true )]
    [InlineData( "spikes/One/Value.cs", true )]
    [InlineData( "tools/Wayland.SourceGenerator/Value.cs", false )]
    [InlineData( "vendor/Avalonia.Unicode/Value.cs", false )]
    [InlineData( "tools/Wayland.SourceGeneratorExtra/Value.cs", true )]
    [InlineData( "src/One/obj/Value.cs", false )]
    [InlineData( "src/One/bin/Value.cs", false )]
    public void OnlyBuildOutputsAndTheExactVendorPathsAreExcluded( string path, bool handwritten ) =>
        Assert.Equal( handwritten, SourceSizeRules.IsHandwritten( path ) );

    [Theory]
    [InlineData( 500, true )]
    [InlineData( 501, false )]
    public void TheFileLimitCountsAllLinesWithOrWithoutAFinalNewline( int lines, bool allowed )
    {
        var source = string.Join( '\n', Enumerable.Repeat( "// comment", lines ) );

        Assert.Equal( lines, SourceSizeRules.LineCount( source ) );
        Assert.Equal( lines, SourceSizeRules.LineCount( source + "\n" ) );
        Assert.Equal( allowed, SourceSizeRules.LineCount( source ) <= SourceSizeRules.FileLines );
    }

    [Fact]
    public void AClassBudgetCombinesAllPartialFilesAndEveryInstanceFieldVariable( )
    {
        var first = Tree( "namespace Example; partial class Shared<T>\n{\n int a, b;\n static int c;\n const int d = 0;\n}\n", "First.cs" );
        var second = Tree( "namespace Example; partial class Shared<T>\n{\n int e;\n}\n", "Second.cs" );
        var size = Assert.Single( SourceSizeRules.Classes( [first, second] ) );

        Assert.Equal( "src/Probe:Example.Shared`1", size.Name );
        Assert.Equal( 10, size.Lines );
        Assert.Equal( 2, size.Files );
        Assert.Equal( 3, size.Fields );
    }

    [Fact]
    public void NestedGenericAndFileLocalClassesHaveSeparateBudgets( )
    {
        var first = Tree( "namespace Example; class Outer { class Inner {} } class Outer<T> {} file class Local {}", "First.cs" );
        var second = Tree( "namespace Example; file class Local {}", "Second.cs" );
        var sizes = SourceSizeRules.Classes( [first, second] );

        var unique = sizes
            .Select( size => size.Name )
            .Distinct( StringComparer.Ordinal )
            .Count( );

        Assert.Equal( 5, sizes.Length );
        Assert.Equal( 5, unique );
    }

    [Theory]
    [InlineData( 1500, 10, 30, false )]
    [InlineData( 1501, 10, 30, true )]
    [InlineData( 1500, 11, 30, true )]
    [InlineData( 1500, 10, 31, true )]
    public void EachClassLimitIsEnforcedIndependently( int lines, int files, int fields, bool over )
    {
        var size = new SourceSizeRules.ClassSize( "Probe", lines, files, fields );

        Assert.Equal( over, size.IsOverBudget );
        Assert.Equal( over, SourceSizeRules.Unlisted( [size], [] ).Length == 1 );
    }

    [Fact]
    public void EveryBaselineDimensionCanOnlyShrinkAndAnImprovementMustLowerTheEntry( )
    {
        var baseline = new SourceSizeRules.ClassSize( "Probe", 1700, 12, 40 );
        var larger = new[] { baseline with { Lines = 1701 }, baseline with { Files = 13 }, baseline with { Fields = 41 } };
        foreach ( var size in larger )
        {
            Assert.Equal( [size], SourceSizeRules.Unlisted( [size], [baseline] ) );
        }

        var smaller = baseline with { Fields = 39 };

        Assert.Empty( SourceSizeRules.Unlisted( [smaller], [baseline] ) );
        Assert.Equal( [baseline], SourceSizeRules.Stale( [smaller], [baseline] ) );
        Assert.Equal( [baseline], SourceSizeRules.Stale( [], [baseline] ) );
        Assert.Equal( [baseline], SourceSizeRules.Stale( [new( "Probe", 1500, 10, 30 )], [baseline] ) );
        Assert.Empty( SourceSizeRules.Stale( [baseline], [baseline] ) );
    }

    private static SyntaxTree Tree( string source, string file ) => CSharpSyntaxTree.ParseText( source, path: "src/Probe/" + file );

    private static SourceSizeRules.ClassSize[] LoadClasses( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var trees = SourceSizeRules
            .Files( root )
            .Select( path => CSharpSyntaxTree.ParseText( File.ReadAllText( Path.Combine( root, path ) ), path: path ) );

        return SourceSizeRules.Classes( trees );
    }
}
