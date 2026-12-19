using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Production code stays free of unsafe C# and unsafe-laundering APIs. Only the C-ABI boundary assemblies
/// (<c>Config</c> for generated <c>LibraryImport</c> OS syscalls, <c>Platform.Wayland</c> for generated Wayland bindings,
/// and <c>Platform.Mac</c> for Objective-C blocks) may enable <c>AllowUnsafeBlocks</c>.
/// </summary>
public sealed class UnsafeCodeGuardTests
{
    private const string DiagnosticsSymbol = "WAYSCRIBER_DIAGNOSTICS";

    private static readonly CSharpParseOptions[] ParseModes =
    [
        CSharpParseOptions.Default,
        CSharpParseOptions.Default.WithPreprocessorSymbols( DiagnosticsSymbol )
    ];

    private static readonly HashSet<string> AllowedUnsafeAssemblies = new( StringComparer.Ordinal )
    {
        "Config",
        "Platform.Wayland",
        "Platform.Mac"
    };

    private static readonly HashSet<string> AllowedHandwrittenUnsafeProjects = new( StringComparer.Ordinal )
    {
        "Platform.Wayland",
        "Platform.Mac"
    };

    private static readonly HashSet<string> AllowedImportProjects = new( StringComparer.Ordinal )
    {
        "Config",
        "Platform.Wayland",
        "Platform.Mac"
    };

    private static readonly HashSet<string> ForbiddenUnsafeMembers = new( StringComparer.Ordinal )
    {
        "GetReference",
        "GetArrayDataReference",
        "CreateSpan",
        "CreateReadOnlySpan",
        "LoadUnsafe",
        "StoreUnsafe"
    };

    private static readonly HashSet<string> ForbiddenUnsafeTypes = new( StringComparer.Ordinal )
    {
        "System.Runtime.CompilerServices.Unsafe",
        "System.Runtime.InteropServices.NativeMemory"
    };

    private static readonly HashSet<string> GuardedMemberContainers = new( StringComparer.Ordinal )
    {
        "System.Runtime.InteropServices.MemoryMarshal",
        "System.Runtime.Intrinsics.Vector128",
        "System.Runtime.Intrinsics.Vector256",
        "System.Runtime.Intrinsics.Vector512"
    };

    private static readonly HashSet<string> ImportAttributes = new( StringComparer.Ordinal )
    {
        "DllImport",
        "DllImportAttribute",
        "LibraryImport",
        "LibraryImportAttribute"
    };

    [Fact]
    public void OnlyAllowlistedProductionProjectsEnableUnsafeBlocksOrEmitUnverifiableCode( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var violations = new List<string>( );
        foreach ( var project in ArchitectureRules.AllowedReferences.Keys )
        {
            if ( AllowedUnsafeAssemblies.Contains( project ) )
            {
                continue;
            }

            var directory = ProjectModel.ProjectDirectory( root, project );
            var csproj = Path.Combine( directory, "SharpMarker." + project + ".csproj" );
            var allowsUnsafe = XDocument
                .Load( csproj )
                .Descendants( "AllowUnsafeBlocks" )
                .Any( element => string.Equals( element.Value.Trim( ), "true", StringComparison.OrdinalIgnoreCase ) );

            if ( allowsUnsafe )
            {
                violations.Add( $"{project}: AllowUnsafeBlocks must not be enabled" );
            }

            var assembly = Assembly.Load( "SharpMarker." + project );
            var unverifiable = assembly
                .GetModules( )
                .Any( module => module.IsDefined( typeof( UnverifiableCodeAttribute ), inherit: false ) );

            if ( unverifiable )
            {
                violations.Add( $"{project}: assembly must not carry UnverifiableCodeAttribute" );
            }

            CollectPInvokeMetadataViolations( project, assembly.Location, violations );
        }

        Assert.Empty( violations );
    }

    [Fact]
    public void HandwrittenProductionSemanticsOutsidePlatformInteropReferenceNoUnsafeApis( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var violations = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var project in ArchitectureRules.AllowedReferences.Keys )
        {
            if ( AllowedHandwrittenUnsafeProjects.Contains( project ) )
            {
                continue;
            }

            var directory = ProjectModel.ProjectDirectory( root, project );
            var allowImports = AllowedImportProjects.Contains( project );
            var compilation = ProjectModel.Load( root, project );
            foreach ( var tree in compilation.SyntaxTrees )
            {
                if ( !ProjectModel.IsHandwritten( directory, tree.FilePath ) )
                {
                    continue;
                }

                var relative = Path
                    .GetRelativePath( root, tree.FilePath )
                    .Replace( '\\', '/' );

                var model = compilation.GetSemanticModel( tree );
                var syntaxRoot = tree.GetRoot( TestContext.Current.CancellationToken );
                CollectSemanticViolations( project, relative, syntaxRoot, model, allowImports, violations );
            }
        }

        Assert.Empty( violations );
    }

    [Fact]
    public void HandwrittenProductionFilesOutsidePlatformInteropContainNoUnsafeSyntaxOrImports( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var violations = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var project in ArchitectureRules.AllowedReferences.Keys )
        {
            var directory = ProjectModel.ProjectDirectory( root, project );
            var allowHandwrittenUnsafe = AllowedHandwrittenUnsafeProjects.Contains( project );
            var allowImports = AllowedImportProjects.Contains( project );
            foreach ( var file in Directory.EnumerateFiles( directory, "*.cs", SearchOption.AllDirectories ) )
            {
                if ( !ProjectModel.IsHandwritten( directory, file ) )
                {
                    continue;
                }

                var relative = Path
                    .GetRelativePath( root, file )
                    .Replace( '\\', '/' );

                var source = File.ReadAllText( file );
                foreach ( var options in ParseModes )
                {
                    var tree = CSharpSyntaxTree.ParseText( source, options, path: relative,
                        cancellationToken: TestContext.Current.CancellationToken );

                    var syntaxRoot = tree.GetRoot( TestContext.Current.CancellationToken );
                    if ( !allowHandwrittenUnsafe )
                    {
                        CollectUnsafeSyntaxViolations( relative, syntaxRoot, violations );
                    }

                    if ( !allowImports )
                    {
                        CollectImportViolations( relative, syntaxRoot, violations );
                    }
                }
            }
        }

        Assert.Empty( violations );
    }

    private static void CollectPInvokeMetadataViolations( string project, string assemblyPath, List<string> violations )
    {
        using var stream = File.OpenRead( assemblyPath );
        using var pe = new PEReader( stream );
        var reader = pe.GetMetadataReader( );
        foreach ( var handle in reader.MethodDefinitions )
        {
            var method = reader.GetMethodDefinition( handle );
            if ( (method.Attributes & MethodAttributes.PinvokeImpl) != 0 )
            {
                violations.Add( $"{project}: P/Invoke method '{reader.GetString( method.Name )}' belongs in Config or a platform project" );
            }
        }
    }

    private static void CollectSemanticViolations( string project, string path, SyntaxNode root, SemanticModel model, bool allowImports,
        HashSet<string> violations )
    {
        foreach ( var name in root
                     .DescendantNodes( )
                     .OfType<SimpleNameSyntax>( ) )
        {
            var symbol = model.GetSymbolInfo( name, TestContext.Current.CancellationToken ).Symbol;
            if ( symbol is null )
            {
                continue;
            }

            if ( symbol is INamedTypeSymbol type )
            {
                var fullName = FullTypeName( type );
                if ( ForbiddenUnsafeTypes.Contains( fullName ) )
                {
                    violations.Add( $"{path}:{Line( name )}: {fullName} is forbidden" );
                }

                continue;
            }

            if ( symbol.ContainingType is not { } owner )
            {
                continue;
            }

            var ownerName = FullTypeName( owner );
            if ( ForbiddenUnsafeTypes.Contains( ownerName ) )
            {
                violations.Add( $"{path}:{Line( name )}: {ownerName}.{symbol.Name} is forbidden" );
            }
            else if ( GuardedMemberContainers.Contains( ownerName ) && ForbiddenUnsafeMembers.Contains( symbol.Name ) )
            {
                violations.Add( $"{path}:{Line( name )}: {ownerName}.{symbol.Name} is forbidden" );
            }
            else if ( !allowImports && ownerName == "System.Runtime.InteropServices.Marshal" )
            {
                // Avalonia's WriteableBitmap exposes ILockedFramebuffer.Address as an IntPtr, so Configurator keeps Marshal.Copy only.
                if ( project != "Configurator" || symbol.Name != "Copy" )
                {
                    violations.Add( $"{path}:{Line( name )}: {ownerName}.{symbol.Name} is forbidden" );
                }
            }
        }
    }

    private static string FullTypeName( INamedTypeSymbol type )
    {
        var ns = type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString( );

        return string.IsNullOrEmpty( ns ) ? type.MetadataName : $"{ns}.{type.MetadataName}";
    }

    private static void CollectUnsafeSyntaxViolations( string path, SyntaxNode root, HashSet<string> violations )
    {
        foreach ( var token in root.DescendantTokens( ) )
        {
            if ( token.IsKind( SyntaxKind.UnsafeKeyword ) )
            {
                violations.Add( $"{path}:{Line( token )}: unsafe keyword is forbidden" );
            }
        }

        foreach ( var node in root.DescendantNodes( ) )
        {
            if ( node is FixedStatementSyntax or PointerTypeSyntax or FunctionPointerTypeSyntax )
            {
                violations.Add( $"{path}:{Line( node )}: {node.Kind( )} is forbidden" );
            }
        }
    }

    private static void CollectImportViolations( string path, SyntaxNode root, HashSet<string> violations )
    {
        foreach ( var attribute in root
                     .DescendantNodes( )
                     .OfType<AttributeSyntax>( ) )
        {
            var raw = attribute.Name.ToString( );
            var tail = raw.Contains( '.' ) ? raw[(raw.LastIndexOf( '.' ) + 1)..] : raw;
            if ( ImportAttributes.Contains( tail ) )
            {
                violations.Add( $"{path}:{Line( attribute )}: native import attribute [{raw}] belongs in Config or a platform project" );
            }
        }
    }

    private static int Line( SyntaxNode node ) => node
        .GetLocation( )
        .GetLineSpan( )
        .StartLinePosition.Line + 1;

    private static int Line( SyntaxToken token ) => token
        .GetLocation( )
        .GetLineSpan( )
        .StartLinePosition.Line + 1;
}
