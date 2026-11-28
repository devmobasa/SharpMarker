using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using SharpMarker.Foundation;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Foundation's Result is a union the compiler checks: a switch that misses a case, outer or nested inside the error union, does not build.
/// The compiler does not ask for the empty arms (<c>null</c>, and <c>{ Error: null }</c> for an error union), so the fixture names them.
/// </summary>
public sealed class ResultExhaustivenessTests
{
    private const string MissingCaseDiagnostic = "CS8509";

    private const string Reader = """
        using SharpMarker.Foundation;

        public sealed record Missing;

        public sealed record Corrupt;

        public union Problem( Missing, Corrupt );

        public static class Probe
        {
            public static string Read( Result<int, Problem> result ) => result switch
            {
                Ok<int> => "ok",
                Err<Problem> { Error: Missing } => "missing",
                Err<Problem> { Error: Corrupt } => "corrupt",
                Err<Problem> { Error: null } => "none",
                null => "empty"
            };
        }
        """;

    [Fact]
    public void ASwitchThatNamesEveryCaseBuilds( )
    {
        var diagnostics = Diagnostics( Reader ).ToArray( );

        Assert.DoesNotContain( diagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error );
        Assert.DoesNotContain( diagnostics, diagnostic => diagnostic.Id == MissingCaseDiagnostic );
    }

    [Theory]
    [InlineData( "Ok<int> => \"ok\"," )]
    [InlineData( "Err<Problem> { Error: Corrupt } => \"corrupt\"," )]
    public void ASwitchThatMissesACaseDoesNotBuild( string arm )
    {
        var source = Reader.Replace( arm, string.Empty, StringComparison.Ordinal );

        Assert.NotEqual( Reader, source );
        Assert.Contains( Diagnostics( source ), diagnostic => diagnostic.Id == MissingCaseDiagnostic );
    }

    private static IEnumerable<Diagnostic> Diagnostics( string source )
    {
        var tree = CSharpSyntaxTree.ParseText( source, new CSharpParseOptions( LanguageVersion.Latest ) );
        var compilation = CSharpCompilation.Create( "ResultFixture", [tree], References( ),
            new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable ) );

        return compilation.GetDiagnostics( );
    }

    private static IEnumerable<MetadataReference> References( )
    {
        var runtime = (( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!).Split( Path.PathSeparator );

        return runtime
            .Append( typeof( Backoff ).Assembly.Location )
            .Distinct( StringComparer.Ordinal )
            .Select( path => MetadataReference.CreateFromFile( path ) );
    }
}
