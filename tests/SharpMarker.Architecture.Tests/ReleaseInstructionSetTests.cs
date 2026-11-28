using System.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// The release binary is Native AOT for the default x86-64-v2 baseline. It accelerates 128-bit vectors only, and never reports AVX2: AOT
/// code does not look at the CPU again. Product code written for wider or platform-specific vectors would therefore run only under the
/// test JIT, never for users. Raising the baseline is a release decision; when it is made, change these rules with it.
/// </summary>
public sealed class ReleaseInstructionSetTests
{
    private const string BaselineProperty = "IlcInstructionSet";

    private const string IntrinsicsNamespace = "System.Runtime.Intrinsics";

    private const int EvaluateTimeoutSeconds = 60;

    private static readonly string[] PlatformNamespaces = [IntrinsicsNamespace + ".X86", IntrinsicsNamespace + ".Arm", IntrinsicsNamespace + ".Wasm"];

    private static readonly string[] WideVectors = ["Vector256", "Vector512"];

    // Project files set properties through evaluation, which the theory below asks MSBuild for; documentation may name the property.
    private static readonly string[] EvaluatedOrDocumentation = [".csproj", ".props", ".targets", ".md"];

    private static readonly string ThisFile = "tests/SharpMarker.Architecture.Tests/" + nameof( ReleaseInstructionSetTests ) + ".cs";

    [Theory]
    [InlineData( "src/SharpMarker.App/SharpMarker.App.csproj" )]
    [InlineData( "src/SharpMarker.Configurator/SharpMarker.Configurator.csproj" )]
    public async Task AReleasePublishKeepsTheDefaultInstructionSet( string project )
    {
        var value = await EvaluatedProperty( project, BaselineProperty );

        Assert.Equal( string.Empty, value );
    }

    // Scripts, workflows, packaging and tooling build the publish command lines; none may pass the property there either.
    [Fact]
    public void NoPublishCommandRaisesTheReleaseInstructionSet( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var offenders = ProjectModel
            .TrackedPaths( )
            .Where( path => path != ThisFile && !EvaluatedOrDocumentation.Any( extension => path.EndsWith( extension, StringComparison.Ordinal ) ) )
            .Where( path => File.Exists( Path.Combine( root, path ) ) )
            .Where( path => File
                .ReadAllText( Path.Combine( root, path ) )
                .Contains( BaselineProperty, StringComparison.OrdinalIgnoreCase ) )
            .ToArray( );

        Assert.Empty( offenders );
    }

    [Fact]
    public void ProductCodeUsesOnlyVectorsTheReleaseBaselineAccelerates( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var offenders = new List<string>( );
        foreach ( var project in ArchitectureRules.AllowedReferences.Keys )
        {
            var compilation = ProjectModel.Load( root, project );
            foreach ( var tree in compilation.SyntaxTrees )
            {
                offenders.AddRange( Unaccelerated( compilation.GetSemanticModel( tree ), tree ) );
            }
        }

        Assert.Empty( offenders );
    }

    /// <summary>Every name in the tree that binds to a platform intrinsic, a wide vector, or a member that takes or returns one.</summary>
    private static IEnumerable<string> Unaccelerated( SemanticModel model, SyntaxTree tree ) => tree
        .GetRoot( )
        .DescendantNodes( )
        .OfType<SimpleNameSyntax>( )
        .Where( name => IsUnaccelerated( model.GetSymbolInfo( name ).Symbol ) )
        .Select( name => $"{tree.FilePath}:{tree.GetLineSpan( name.Span ).StartLinePosition.Line + 1}: {name}" );

    private static bool IsUnaccelerated( ISymbol? symbol ) => symbol switch
    {
        INamespaceSymbol space => IsPlatformNamespace( space ),
        ITypeSymbol type => IsUnacceleratedType( type ),
        IMethodSymbol method => HasUnacceleratedSignature( method ),
        IPropertySymbol property => IsUnacceleratedType( property.ContainingType ) || IsUnacceleratedType( property.Type ),
        IFieldSymbol field => IsUnacceleratedType( field.ContainingType ) || IsUnacceleratedType( field.Type ),
        ILocalSymbol local => IsUnacceleratedType( local.Type ),
        IParameterSymbol parameter => IsUnacceleratedType( parameter.Type ),
        _ => false
    };

    private static bool HasUnacceleratedSignature( IMethodSymbol method ) => IsUnacceleratedType( method.ContainingType ) ||
        IsUnacceleratedType( method.ReturnType ) || method.Parameters.Any( parameter => IsUnacceleratedType( parameter.Type ) );

    private static bool IsUnacceleratedType( ITypeSymbol? type ) => type switch
    {
        null => false,
        IArrayTypeSymbol array => IsUnacceleratedType( array.ElementType ),
        IPointerTypeSymbol pointer => IsUnacceleratedType( pointer.PointedAtType ),
        _ => IsPlatformNamespace( type.ContainingNamespace ) || IsWideVector( type.OriginalDefinition )
    };

    private static bool IsWideVector( ITypeSymbol type ) =>
        WideVectors.Contains( type.Name ) && type.ContainingNamespace?.ToDisplayString( ) == IntrinsicsNamespace;

    private static bool IsPlatformNamespace( INamespaceSymbol? space ) => space is not null && PlatformNamespaces.Contains( space.ToDisplayString( ) );

    /// <summary>
    /// A property as MSBuild evaluates it for a release publish, with the properties <c>install-local.sh</c> and <c>NativePublish</c> pass:
    /// Release, linux-x64, self-contained, Native AOT, no debug symbols. A value set inside a target escapes evaluation; the native lane reads
    /// the compiler's own response file for that.
    /// </summary>
    private static async Task<string> EvaluatedProperty( string project, string property )
    {
        var dotnet = Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet";
        var info = new ProcessStartInfo( dotnet )
        {
            WorkingDirectory = ProjectModel.RepositoryRoot( ),
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        string[] arguments =
        [
            "msbuild", project, "-getProperty:" + property, "-p:Configuration=Release", "-p:RuntimeIdentifier=linux-x64", "-p:SelfContained=true",
            "-p:PublishAot=true", "-p:DebugSymbols=false", "-p:DebugType=None", "-nodeReuse:false"
        ];
        foreach ( var argument in arguments )
        {
            info.ArgumentList.Add( argument );
        }

        using var process = Process.Start( info );
        if ( process is null )
        {
            throw new InvalidOperationException( "Could not start MSBuild." );
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( EvaluateTimeoutSeconds ) );
        var output = process.StandardOutput.ReadToEndAsync( deadline.Token );
        var error = process.StandardError.ReadToEndAsync( deadline.Token );
        try
        {
            await process.WaitForExitAsync( deadline.Token );
        }
        finally
        {
            if ( !process.HasExited )
            {
                process.Kill( entireProcessTree: true );
                await process.WaitForExitAsync( CancellationToken.None );
            }
        }

        var text = await output;
        Assert.True( process.ExitCode == 0, text + await error );

        return text.Trim( );
    }
}
