using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Wayscriber.Architecture.Tests;

/// <summary>A small file cannot hide an unbounded class spread across partials.</summary>
public sealed class SourceSizeTests
{
    private sealed record MeasuredSources( (string Path, int Lines)[] Files, SourceSizeRules.ClassSize[] Classes );

    private static readonly Lazy<MeasuredSources> Measured = new( LoadSources, LazyThreadSafetyMode.ExecutionAndPublication );

    [Fact]
    public void HandwrittenCSharpFilesHaveAtMostFiveHundredLines( )
    {
        var oversized = Measured.Value.Files
            .Where( file => file.Lines > SourceSizeRules.FileLines )
            .Select( file => $"{file.Path}: {file.Lines} lines" )
            .ToArray( );

        const string advice = "Every handwritten C# file may have at most 500 lines. " +
                              "Split oversized files by responsibility into a separate class or partial file, then re-run Wayscriber.Architecture.Tests.";

        Assert.True( oversized.Length == 0, string.Join( Environment.NewLine, oversized.Append( advice ) ) );
    }

    [Fact]
    public void ClassesStayWithinTheBudgetOrTheCeilingOfTheirRow( )
    {
        var baseline = SourceSizeRules.ReadBaseline( ProjectModel.RepositoryRoot( ) );
        var unlisted = SourceSizeRules.Unlisted( Measured.Value.Classes, baseline );
        const string advice = "Classes have a 1,500-line and 30-instance-field budget across all partial files. " +
                              "Move a concern into another class, or raise the ceiling rounded up to the next 50 lines in " +
                              SourceSizeRules.BaselineFile + " with the reason in the commit message.";

        Assert.True( unlisted.Length == 0, string.Join( Environment.NewLine, unlisted.Select( size => size.ToString( ) ).Append( advice ) ) );
    }

    [Fact]
    public void RemovedOrSmallerClassOffendersLeaveOrLowerTheirBaseline( )
    {
        var baseline = SourceSizeRules.ReadBaseline( ProjectModel.RepositoryRoot( ) );
        var stale = SourceSizeRules.Stale( Measured.Value.Classes, baseline );

        var unique = baseline
            .Select( size => size.Name )
            .Distinct( StringComparer.Ordinal )
            .Count( );

        Assert.True( baseline.Length == unique,
            "Duplicate class rows found in " + SourceSizeRules.BaselineFile + ". Remove duplicate entries and re-run Wayscriber.Architecture.Tests." );

        const string advice = "Update " + SourceSizeRules.BaselineFile +
                              ": remove rows back within 1,500 lines and 30 fields, or lower rows more than 100 lines above measured size " +
                              "to the next 50-line step.";

        Assert.True( stale.Length == 0, string.Join( Environment.NewLine, stale.Select( DescribeStaleRow ).Append( advice ) ) );
    }

    [Fact]
    public void EveryRowRoundsItsLinesToTheRowStep( )
    {
        var baseline = SourceSizeRules.ReadBaseline( ProjectModel.RepositoryRoot( ) );
        var unrounded = baseline
            .Where( row => row.Lines % SourceSizeRules.RowStepLines != 0 )
            .Select( row => row.ToString( ) )
            .ToArray( );

        const string advice = "Line ceilings in " + SourceSizeRules.BaselineFile +
                              " must be multiples of 50. Round each reported row up to the next multiple of 50.";

        Assert.True( unrounded.Length == 0, string.Join( Environment.NewLine, unrounded.Append( advice ) ) );
    }

    [Theory]
    [InlineData( "src/One/Value.cs", true )]
    [InlineData( "tests/One/Value.cs", true )]
    [InlineData( "tools/One/Value.cs", true )]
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
        Assert.Equal( 3, size.Fields );
    }

    [Theory]
    [InlineData( "PanelText", "", 0 )]
    [InlineData( "PanelText", "private readonly Func<string, string> _transform;", 0 )]
    [InlineData( "PanelText", "private bool _disposed;", 41 )]
    [InlineData( "Panel", "", 40 )]
    public void OnlyATextClassWithoutStateLeavesItsFieldsOutOfTheBudget( string name, string otherField, int counted )
    {
        var messages = Enumerable
            .Range( 0, 40 )
            .Select( index => $"string _message{index};" );

        var first = Tree( $"partial class {name}\n{{\n{string.Join( '\n', messages )}\n}}\n", "First.cs" );
        var second = Tree( $"partial class {name}\n{{\n{otherField}\n}}\n", "Second.cs" );

        var size = Assert.Single( SourceSizeRules.Classes( [first, second] ) );

        Assert.Equal( counted, size.Fields );
        Assert.Equal( 47, size.Lines );
    }

    [Theory]
    [InlineData( "abstract class", 3 )]
    [InlineData( "abstract record", 0 )]
    public void AnAutoPropertyCountsAsAFieldInAClassButNotInARecord( string kind, int counted )
    {
        const string Members = """
            int Settable { get; set; }
            int ReadOnly { get; }
            int Initial { get; init; }
            int Computed => 1;
            int Written { get { return 1; } set { } }
            static int Shared { get; set; }
            abstract int Open { get; set; }
            """;

        var size = Assert.Single( SourceSizeRules.Classes( [Tree( $"{kind} Probe\n{{\n{Members}\n}}\n", "Probe.cs" )] ) );

        Assert.Equal( counted, size.Fields );
    }

    [Theory]
    [InlineData( "int Value { get; set { field = value; } }" )]
    [InlineData( "int Value { get; set { Refresh( ); } }" )]
    [InlineData( "int Value { get => field; set => field = value; }" )]
    [InlineData( "string Value => field ??= Load( );" )]
    public void APropertyWithOneAutomaticAccessorOrTheFieldKeywordCountsAsOneField( string property )
    {
        var size = Assert.Single( SourceSizeRules.Classes( [Tree( $"class Probe {{ {property} }}", "Probe.cs" )] ) );

        Assert.Equal( 1, size.Fields );
    }

    [Theory]
    [InlineData( "string Title { get; } string Hint { get; init; }", 0 )]
    [InlineData( "string Title { get; set; }", 0 )]
    [InlineData( "bool _disposed; string _message; string Title { get; } string Hint { get; init; }", 2 )]
    [InlineData( "bool _disposed; string Title { get; set; }", 2 )]
    [InlineData( "string _message; string Title { get; } bool Shown { get; set; }", 2 )]
    public void ATextClassWithStateCountsItsFieldsAndSettablePropertiesOnly( string members, int counted )
    {
        var size = Assert.Single( SourceSizeRules.Classes( [Tree( $"class PanelText {{ {members} }}", "PanelText.cs" )] ) );

        Assert.Equal( counted, size.Fields );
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
    [InlineData( 1500, 30, false )]
    [InlineData( 1501, 30, true )]
    [InlineData( 1500, 31, true )]
    public void EachClassLimitIsEnforcedIndependently( int lines, int fields, bool over )
    {
        var size = new SourceSizeRules.ClassSize( "Probe", lines, fields );

        Assert.Equal( over, size.IsOverBudget );
        Assert.Equal( over, SourceSizeRules.Unlisted( [size], [] ).Length == 1 );
    }

    [Fact]
    public void ARowIsACeilingAndLeavesWhenItIsNoLongerNeeded( )
    {
        var baseline = new SourceSizeRules.ClassSize( "Probe", 1700, 40 );
        var larger = new[] { baseline with { Lines = 1701 }, baseline with { Fields = 41 } };
        foreach ( var size in larger )
        {
            Assert.Equal( [size], SourceSizeRules.Unlisted( [size], [baseline] ) );
        }

        var allowed = new[] { baseline, baseline with { Fields = 39 }, baseline with { Lines = 1600 } };
        foreach ( var size in allowed )
        {
            Assert.Empty( SourceSizeRules.Unlisted( [size], [baseline] ) );
            Assert.Empty( SourceSizeRules.Stale( [size], [baseline] ) );
        }

        Assert.Equal( [baseline], SourceSizeRules.Stale( [baseline with { Lines = 1599 }], [baseline] ) );
        Assert.Equal( [baseline], SourceSizeRules.Stale( [], [baseline] ) );
        Assert.Equal( [baseline], SourceSizeRules.Stale( [new( "Probe", 1500, 30 )], [baseline] ) );
    }

    [Fact]
    public void AClassListedOnlyForItsFieldsMayGrowWithinTheLineBudget( )
    {
        var baseline = new SourceSizeRules.ClassSize( "Probe", 238, 42 );
        var grown = baseline with { Lines = 900 };

        Assert.Empty( SourceSizeRules.Unlisted( [grown], [baseline] ) );
        Assert.Empty( SourceSizeRules.Stale( [grown], [baseline] ) );
    }

    private static string DescribeStaleRow( SourceSizeRules.ClassSize row )
    {
        var size = Measured.Value.Classes.SingleOrDefault( candidate => candidate.Name == row.Name );
        var measured = size?.ToString( ) ?? "no such class";

        return $"row {row}, measured {measured} - remove the row, or lower it to the measured lines rounded up to the next {SourceSizeRules.RowStepLines}";
    }

    private static SyntaxTree Tree( string source, string file ) => CSharpSyntaxTree.ParseText( source, path: "src/Probe/" + file );

    private static MeasuredSources LoadSources( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var paths = SourceSizeRules.Files( root );
        var files = new (string Path, int Lines)[paths.Length];
        var trees = new SyntaxTree[paths.Length];
        Parallel.For( 0, paths.Length, index =>
        {
            var path = paths[index];
            var source = File.ReadAllText( Path.Combine( root, path ) );
            files[index] = (path, SourceSizeRules.LineCount( source ));
            trees[index] = CSharpSyntaxTree.ParseText( source, path: path );
        } );

        return new( files, SourceSizeRules.Classes( trees ) );
    }
}
