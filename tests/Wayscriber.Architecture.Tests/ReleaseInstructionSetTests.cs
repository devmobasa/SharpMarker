using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wayscriber.Architecture.Tests;

/// <summary>
/// The release binary is Native AOT for the default x86-64-v2 baseline. It accelerates 128-bit vectors only, and never reports AVX2: AOT
/// code does not look at the CPU again. Product code written for wider or platform-specific vectors would therefore run only under the
/// test JIT, never for users. Raising the baseline is a release decision; when it is made, change these rules with it.
/// </summary>
public sealed class ReleaseInstructionSetTests
{
    private const string BaselineProperty = "IlcInstructionSet";

    private const int EvaluateTimeoutSeconds = 60;

    // Project files set properties through evaluation, which the theory below asks MSBuild for; documentation may name the property,
    // and binary assets contain no publish command lines.
    private static readonly string[] IgnoredExtensions =
    [
        ".csproj", ".props", ".targets", ".md",
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".ico", ".icns",
        ".mp4", ".webm", ".ttf", ".otf", ".woff", ".woff2",
        ".pdf", ".zip", ".gz", ".dll", ".exe", ".so", ".dylib"
    ];

    private static readonly string ThisFile = "tests/Wayscriber.Architecture.Tests/" + nameof( ReleaseInstructionSetTests ) + ".cs";

    [Theory]
    [InlineData( "src/Wayscriber.App/Wayscriber.App.csproj" )]
    [InlineData( "src/Wayscriber.Configurator/Wayscriber.Configurator.csproj" )]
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
            .Where( path => path != ThisFile && !IgnoredExtensions.Any( extension => path.EndsWith( extension, StringComparison.OrdinalIgnoreCase ) ) )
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
        var work = new ConcurrentBag<(Compilation Compilation, SyntaxTree Tree)>( );
        Parallel.ForEach( ArchitectureRules.AllowedReferences.Keys, project =>
        {
            var compilation = ProjectModel.Load( root, project );
            foreach ( var tree in compilation.SyntaxTrees )
            {
                work.Add( (compilation, tree) );
            }
        } );

        var offenders = new ConcurrentBag<string>( );
        Parallel.ForEach( work, item =>
        {
            var model = item.Compilation.GetSemanticModel( item.Tree );
            foreach ( var offender in Unaccelerated( model, item.Tree ) )
            {
                offenders.Add( offender );
            }
        } );

        Assert.Empty( offenders.Order( StringComparer.Ordinal ) );
    }

    [Theory]
    [InlineData( "using System.Runtime.Intrinsics; class Probe { Vector256<byte> Make() => Vector256<byte>.Zero; }" )]
    [InlineData( "using System.Runtime.Intrinsics; class Probe { Vector512<byte> Make() => Vector512<byte>.Zero; }" )]
    [InlineData( "using System.Runtime.Intrinsics.X86; class Probe { bool Check() => Avx2.IsSupported; }" )]
    [InlineData( "class Probe { bool Check() => System.Runtime.Intrinsics.Arm.AdvSimd.IsSupported; }" )]
    [InlineData( "class Probe { bool Check() => System.Runtime.Intrinsics.Wasm.PackedSimd.IsSupported; }" )]
    public void WideVectorsAndPlatformIntrinsicsAreRejected( string source )
    {
        var (compilation, tree) = ArchitectureRuleTests.Compile( source, "Probe.cs" );
        var offenders = Unaccelerated( compilation.GetSemanticModel( tree ), tree ).ToArray( );

        Assert.NotEmpty( offenders );
    }

    [Fact]
    public void Baseline128BitVectorsAreAccepted( )
    {
        const string source = "using System.Runtime.Intrinsics; class Probe { Vector128<byte> Make() => Vector128<byte>.Zero; }";
        var (compilation, tree) = ArchitectureRuleTests.Compile( source, "Probe.cs" );
        var offenders = Unaccelerated( compilation.GetSemanticModel( tree ), tree ).ToArray( );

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

    private static bool HasUnacceleratedSignature( IMethodSymbol method )
    {
        if ( IsUnacceleratedType( method.ContainingType ) || IsUnacceleratedType( method.ReturnType ) )
        {
            return true;
        }

        foreach ( var parameter in method.Parameters )
        {
            if ( IsUnacceleratedType( parameter.Type ) )
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsUnacceleratedType( ITypeSymbol? type ) => type switch
    {
        null => false,
        IArrayTypeSymbol array => IsUnacceleratedType( array.ElementType ),
        IPointerTypeSymbol pointer => IsUnacceleratedType( pointer.PointedAtType ),
        _ => IsPlatformNamespace( type.ContainingNamespace ) || IsWideVector( type.OriginalDefinition )
    };

    private static bool IsWideVector( ITypeSymbol type ) =>
        type.Name is "Vector256" or "Vector512" && IsIntrinsicsNamespace( type.ContainingNamespace );

    private static bool IsPlatformNamespace( INamespaceSymbol? space ) =>
        space is { Name: "X86" or "Arm" or "Wasm" } && IsIntrinsicsNamespace( space.ContainingNamespace );

    private static bool IsIntrinsicsNamespace( INamespaceSymbol? space ) => space is
    {
        Name: "Intrinsics",
        ContainingNamespace:
        {
            Name: "Runtime",
            ContainingNamespace:
            {
                Name: "System",
                ContainingNamespace.IsGlobalNamespace: true
            }
        }
    };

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
