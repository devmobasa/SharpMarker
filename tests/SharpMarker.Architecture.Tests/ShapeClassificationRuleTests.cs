namespace SharpMarker.Architecture.Tests;

/// <summary>Compiled negative controls: every syntax that classifies a concrete shape is rejected outside Kinds and Painters.</summary>
public sealed class ShapeClassificationRuleTests
{
    private const string Declarations = "using System.Collections.Generic; using System.Linq; " +
                                        "abstract record Shape; sealed record BoxShape( int X ) : Shape; sealed record LineShape : Shape; ";

    public static readonly TheoryData<string> ClassificationForms = new( )
    {
        // is expressions and patterns
        "bool Test( Shape shape ) => shape is BoxShape;",
        "bool Test( Shape shape ) => shape is BoxShape box && box.X > 0;",
        "bool Test( Shape shape ) => shape is not BoxShape;",
        "bool Test( Shape shape ) => shape is LineShape or BoxShape;",

        // recursive and property patterns
        "bool Test( Shape shape ) => shape is BoxShape { X: 1 };",
        "bool Test( Shape shape ) => shape is BoxShape( 1 );",

        // as expressions and casts
        "bool Test( Shape shape ) => shape as BoxShape != null;",
        "int Test( Shape shape ) => (( BoxShape ) shape).X;",
        "int Test( IEnumerable<Shape> shapes ) { var total = 0; foreach ( BoxShape box in shapes ) { total += box.X; } return total; }",

        // generic method type arguments, including the Cast<T> that a typed query range variable calls
        "int Test( IEnumerable<Shape> shapes ) => shapes.OfType<BoxShape>( ).Count( );",
        "int Test( IEnumerable<Shape> shapes ) => shapes.Cast<BoxShape>( ).Count( );",
        "static T First<T>( IEnumerable<Shape> shapes ) where T : Shape => shapes.OfType<T>( ).First( ); " +
        "Shape Test( IEnumerable<Shape> shapes ) => First<BoxShape>( shapes );",
        "IEnumerable<int> Test( IEnumerable<Shape> shapes ) => from BoxShape box in shapes select box.X;",

        // typeof comparisons
        "bool Test( Shape shape ) => shape.GetType( ) == typeof( BoxShape );",

        // switch expressions
        "int Test( Shape shape ) => shape switch { BoxShape => 1, _ => 0 };",
        "int Test( Shape shape ) => shape switch { BoxShape box => box.X, _ => 0 };",
        "int Test( Shape shape ) => shape switch { BoxShape { X: > 0 } => 1, _ => 0 };",

        // switch statements
        "int Test( Shape shape ) { switch ( shape ) { case BoxShape: return 1; default: return 0; } }",
        "int Test( Shape shape ) { switch ( shape ) { case BoxShape box: return box.X; default: return 0; } }",
        "int Test( Shape shape ) { switch ( shape ) { case BoxShape { X: 1 }: return 1; default: return 0; } }"
    };

    [Theory]
    [MemberData( nameof( ClassificationForms ) )]
    public void ClassificationOutsideKindsAndPaintersIsRejected( string member )
    {
        var (compilation, tree) = ArchitectureRuleTests.Compile( Declarations + "class Probe { " + member + " }", "Interaction/Probe.cs" );

        var errors = ArchitectureRules.SourceViolations( "Interaction", compilation, tree );

        Assert.Contains( errors, error => error.Contains( "shape classification by BoxShape", StringComparison.Ordinal ) );
    }

    [Theory]
    [MemberData( nameof( ClassificationForms ) )]
    public void ClassificationInsideKindsAndPaintersIsAccepted( string member )
    {
        foreach ( var path in new[] { "Domain/Kinds/BoxKind.cs", "Rendering/Painters/BoxPainter.cs" } )
        {
            var (compilation, tree) = ArchitectureRuleTests.Compile( Declarations + "class Probe { " + member + " }", path );

            Assert.Empty( ArchitectureRules.SourceViolations( "Domain", compilation, tree ) );
        }
    }

    // Constructing, reading and upcasting a known shape, or letting the compiler infer a shape type argument, is not classification.
    [Theory]
    [InlineData( "BoxShape Make( ) => new( 1 ); int Read( BoxShape box ) => box.X; Shape Up( BoxShape box ) => box;" )]
    [InlineData( "IEnumerable<int> Read( BoxShape[] boxes ) => boxes.Select( box => box.X );" )]
    [InlineData( "bool Test( Shape shape ) => shape is Shape { } && typeof( Shape ) != shape.GetType( );" )]
    public void UsingKnownShapesIsAccepted( string member )
    {
        var (compilation, tree) = ArchitectureRuleTests.Compile( Declarations + "class Probe { " + member + " }", "Interaction/Probe.cs" );

        Assert.Empty( ArchitectureRules.SourceViolations( "Interaction", compilation, tree ) );
    }
}
