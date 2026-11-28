using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using SharpMarker.Domain;

namespace SharpMarker.Architecture.Tests;

public sealed class ResizeApiTests
{
    [Theory]
    [InlineData( "new SharpMarker.Domain.ResizeOptions()" )]
    [InlineData( "new SharpMarker.Domain.ResizeOptions(KeepAspect: true)" )]
    public void ResizeCallersMustProvideTheirFixedAnchor( string expression )
    {
        var references = (( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!)
            .Split( Path.PathSeparator )
            .Append( typeof( ResizeOptions ).Assembly.Location )
            .Distinct( )
            .Select( path => MetadataReference.CreateFromFile( path ) );

        var source = "public static class Fixture { public static object Create() => " + expression + "; }";
        var syntax = CSharpSyntaxTree.ParseText( source, cancellationToken: TestContext.Current.CancellationToken );
        var compilation = CSharpCompilation.Create( "ResizeFixture", [syntax], references,
            new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary ) );

        Assert.Contains( compilation.GetDiagnostics( TestContext.Current.CancellationToken ), diagnostic => diagnostic.Id == "CS7036" &&
            diagnostic
                .GetMessage( )
                .Contains( "FixedAnchor", StringComparison.Ordinal ) );
    }
}
