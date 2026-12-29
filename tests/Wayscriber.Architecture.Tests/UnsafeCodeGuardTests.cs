using System.Collections.Concurrent;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wayscriber.Architecture.Tests;

/// <summary>
/// Production code stays free of unsafe C# and unsafe-laundering APIs. Only the C-ABI boundary assemblies
/// (<c>Config</c> for generated <c>LibraryImport</c> OS syscalls, <c>Platform.Wayland</c> for generated Wayland bindings,
/// and <c>Platform.Mac</c> for Objective-C blocks) may enable <c>AllowUnsafeBlocks</c>. Handwritten <c>unsafe</c> syntax
/// and raw-memory <c>Marshal</c> reads/writes are capped per file and may only shrink.
/// </summary>
public sealed class UnsafeCodeGuardTests
{
    private const string DiagnosticsSymbol = "WAYSCRIBER_DIAGNOSTICS";

    private static readonly CSharpParseOptions DefaultParseOptions = CSharpParseOptions.Default;

    private static readonly CSharpParseOptions DiagnosticsParseOptions = CSharpParseOptions.Default.WithPreprocessorSymbols( DiagnosticsSymbol );

    private static readonly HashSet<string> AllowedUnsafeAssemblies = new( StringComparer.Ordinal )
    {
        "Config",
        "Platform.Wayland",
        "Platform.Mac"
    };

    private static readonly Dictionary<string, int> AllowedHandwrittenUnsafeFileBudgets = new( StringComparer.Ordinal )
    {
        ["src/Wayscriber.Platform.Wayland/Capture/CaptureStorage.cs"] = 2,
        ["src/Wayscriber.Platform.Wayland/Interop/WaylandChildRequests.cs"] = 3,
        ["src/Wayscriber.Platform.Wayland/Interop/WaylandDisplay.cs"] = 4,
        ["src/Wayscriber.Platform.Wayland/Interop/WaylandRegistryExtensions.cs"] = 2,
        ["src/Wayscriber.Platform.Mac/MacScreenCaptureBackend.Block.cs"] = 19,
        ["src/Wayscriber.Platform.Mac/MacScreenCaptureBackend.Pixels.cs"] = 3,
        ["src/Wayscriber.Platform.Mac/MacScreenCaptureBackend.Recording.Blocks.cs"] = 25,
        ["src/Wayscriber.Platform.Mac/MacScreenCaptureBackend.RecordingObserver.cs"] = 3,
        ["src/Wayscriber.Platform.Mac/MacVisionTextRecognizer.cs"] = 3
    };

    private static readonly Dictionary<string, int> AllowedRawMemoryMarshalFileBudgets = new( StringComparer.Ordinal )
    {
        ["src/Wayscriber.Config/Integration/SystemFontCatalog.cs"] = 4,
        ["src/Wayscriber.Config/Storage/NativeFiles.cs"] = 1,
        ["src/Wayscriber.Configurator/Settings/Controls/OklchWheel.cs"] = 1,
        ["src/Wayscriber.Configurator/Settings/Pages/Presets/StylePreviewImage.cs"] = 2,
        ["src/Wayscriber.Platform.Mac/MacScreenCaptureBackend.Native.cs"] = 1,
        ["src/Wayscriber.Platform.Mac/MacScreenCaptureBackend.Recording.cs"] = 1,
        ["src/Wayscriber.Platform.Mac/MacScreenCaptureBackend.Recording.Native.cs"] = 2,
        ["src/Wayscriber.Platform.Mac/MacScreenCaptureBackend.RecordingStream.cs"] = 1,
        ["src/Wayscriber.Platform.Mac/MacVisionTextRecognizer.cs"] = 2,
        ["src/Wayscriber.Platform.Wayland/Input/KeyboardLayout.cs"] = 1,
        ["src/Wayscriber.Platform.Wayland/Interop/WaylandRegistryExtensions.cs"] = 1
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
        "System.Numerics.Vector",
        "System.Runtime.InteropServices.MemoryMarshal",
        "System.Runtime.Intrinsics.Vector64",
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
            var csproj = Path.Combine( directory, "Wayscriber." + project + ".csproj" );
            var allowsUnsafe = XDocument
                .Load( csproj )
                .Descendants( "AllowUnsafeBlocks" )
                .Any( element => string.Equals( element.Value.Trim( ), "true", StringComparison.OrdinalIgnoreCase ) );

            if ( allowsUnsafe )
            {
                violations.Add( $"{project}: AllowUnsafeBlocks must not be enabled" );
            }

            var assembly = Assembly.Load( "Wayscriber." + project );
            var unverifiable = assembly
                .GetModules( )
                .Any( module => module.IsDefined( typeof( UnverifiableCodeAttribute ), inherit: false ) );

            if ( unverifiable )
            {
                violations.Add( $"{project}: assembly must not carry UnverifiableCodeAttribute" );
            }

            CollectPInvokeMetadataViolations( project, assembly.Location, violations );
        }

        Assert.True( violations.Count == 0, string.Join( Environment.NewLine, violations ) );
    }

    [Fact]
    public void HandwrittenProductionSemanticsOutsideAllowlistedFilesReferenceNoUnsafeApis( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var cancellation = TestContext.Current.CancellationToken;
        var results = new ConcurrentBag<(HashSet<string> Violations, Dictionary<string, int> Counts)>( );
        Parallel.ForEach( ArchitectureRules.AllowedReferences.Keys, project =>
        {
            var directory = ProjectModel.ProjectDirectory( root, project );
            var allowImports = AllowedImportProjects.Contains( project );
            var compilation = ProjectModel.Load( root, project );
            var trees = compilation.SyntaxTrees
                .Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) )
                .ToArray( );

            Parallel.ForEach( trees, tree =>
            {
                var localViolations = new HashSet<string>( StringComparer.Ordinal );
                var localCounts = new Dictionary<string, int>( StringComparer.Ordinal );
                var relative = Path
                    .GetRelativePath( root, tree.FilePath )
                    .Replace( '\\', '/' );

                var allowUnsafe = AllowedHandwrittenUnsafeFileBudgets.ContainsKey( relative );
                var model = compilation.GetSemanticModel( tree );
                var syntaxRoot = tree.GetRoot( cancellation );
                CollectSemanticViolations( relative, syntaxRoot, model, allowImports, allowUnsafe, cancellation, localViolations, localCounts );
                results.Add( (localViolations, localCounts) );
            } );
        } );

        var violations = new HashSet<string>( StringComparer.Ordinal );
        var rawMarshalCounts = new Dictionary<string, int>( StringComparer.Ordinal );
        MergeResults( results, violations, rawMarshalCounts );
        CheckBudgets( "AllowedRawMemoryMarshalFileBudgets", AllowedRawMemoryMarshalFileBudgets, rawMarshalCounts, violations );
        Assert.True( violations.Count == 0, string.Join( Environment.NewLine, violations.Order( StringComparer.Ordinal ) ) );
    }

    [Fact]
    public void HandwrittenProductionFilesOutsideAllowlistedFilesContainNoUnsafeSyntaxOrImports( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var cancellation = TestContext.Current.CancellationToken;
        var results = new ConcurrentBag<(HashSet<string> Violations, Dictionary<string, int> Counts)>( );
        Parallel.ForEach( ArchitectureRules.AllowedReferences.Keys, project =>
        {
            var directory = ProjectModel.ProjectDirectory( root, project );
            var allowImports = AllowedImportProjects.Contains( project );
            var files = Directory
                .EnumerateFiles( directory, "*.cs", SearchOption.AllDirectories )
                .Where( file => ProjectModel.IsHandwritten( directory, file ) )
                .ToArray( );

            Parallel.ForEach( files, file =>
            {
                var localViolations = new HashSet<string>( StringComparer.Ordinal );
                var localCounts = new Dictionary<string, int>( StringComparer.Ordinal );
                CheckFileSyntaxViolations( root, file, allowImports, cancellation, localViolations, localCounts );
                results.Add( (localViolations, localCounts) );
            } );
        } );

        var violations = new HashSet<string>( StringComparer.Ordinal );
        var unsafeCounts = new Dictionary<string, int>( StringComparer.Ordinal );
        MergeResults( results, violations, unsafeCounts );
        CheckBudgets( "AllowedHandwrittenUnsafeFileBudgets", AllowedHandwrittenUnsafeFileBudgets, unsafeCounts, violations );
        Assert.True( violations.Count == 0, string.Join( Environment.NewLine, violations.Order( StringComparer.Ordinal ) ) );
    }

    private static void CheckFileSyntaxViolations( string root, string file, bool allowImports, CancellationToken cancellation,
        HashSet<string> violations, Dictionary<string, int> unsafeCounts )
    {
        var relative = Path
            .GetRelativePath( root, file )
            .Replace( '\\', '/' );

        var allowUnsafe = AllowedHandwrittenUnsafeFileBudgets.ContainsKey( relative );
        var source = File.ReadAllText( file );
        var defaultRoot = CSharpSyntaxTree
            .ParseText( source, DefaultParseOptions, path: relative, cancellationToken: cancellation )
            .GetRoot( cancellation );

        var maxCount = CheckSyntaxRoot( relative, defaultRoot, allowUnsafe, allowImports, violations );
        if ( defaultRoot.ContainsDirectives )
        {
            var diagnosticsRoot = CSharpSyntaxTree
                .ParseText( source, DiagnosticsParseOptions, path: relative, cancellationToken: cancellation )
                .GetRoot( cancellation );

            maxCount = Math.Max( maxCount, CheckSyntaxRoot( relative, diagnosticsRoot, allowUnsafe, allowImports, violations ) );
        }

        if ( maxCount > 0 )
        {
            unsafeCounts[relative] = maxCount;
        }
    }

    private static int CheckSyntaxRoot( string relative, SyntaxNode syntaxRoot, bool allowUnsafe, bool allowImports, HashSet<string> violations )
    {
        var hits = FindUnsafeSyntax( syntaxRoot ).ToArray( );
        if ( !allowUnsafe )
        {
            foreach ( var (line, description) in hits )
            {
                violations.Add( $"{relative}:{line}: {description} is forbidden" );
            }
        }

        if ( !allowImports )
        {
            CollectImportViolations( relative, syntaxRoot, violations );
        }

        return hits.Length;
    }

    private static void MergeResults( IEnumerable<(HashSet<string> Violations, Dictionary<string, int> Counts)> results,
        HashSet<string> violations, Dictionary<string, int> counts )
    {
        foreach ( var (localViolations, localCounts) in results )
        {
            violations.UnionWith( localViolations );
            foreach ( var (path, count) in localCounts )
            {
                counts[path] = counts.GetValueOrDefault( path ) + count;
            }
        }
    }

    private static void CheckBudgets( string budgetName, Dictionary<string, int> allowed, Dictionary<string, int> observed,
        HashSet<string> violations )
    {
        foreach ( var (path, count) in observed )
        {
            if ( !allowed.TryGetValue( path, out var limit ) )
            {
                violations.Add( $"{path}: {count} occurrence(s) not allowlisted in {budgetName}" );
            }
            else if ( count > limit )
            {
                violations.Add( $"{path}: {count} exceeds {budgetName} budget of {limit}" );
            }
            else if ( count < limit )
            {
                violations.Add( $"{path}: lower {budgetName} budget from {limit} to {count}" );
            }
        }

        foreach ( var path in allowed.Keys )
        {
            if ( !observed.ContainsKey( path ) )
            {
                violations.Add( $"{path}: remove stale entry from {budgetName}" );
            }
        }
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

    private static void CollectSemanticViolations( string path, SyntaxNode root, SemanticModel model, bool allowImports,
        bool allowUnsafe, CancellationToken cancellation, HashSet<string> violations, Dictionary<string, int> rawMarshalCounts )
    {
        foreach ( var name in root
                     .DescendantNodes( )
                     .OfType<SimpleNameSyntax>( ) )
        {
            var symbol = model.GetSymbolInfo( name, cancellation ).Symbol;
            if ( symbol is null )
            {
                continue;
            }

            if ( symbol is INamedTypeSymbol type )
            {
                var fullName = FullTypeName( type );
                if ( !allowUnsafe && ForbiddenUnsafeTypes.Contains( fullName ) )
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
            if ( !allowUnsafe && ForbiddenUnsafeTypes.Contains( ownerName ) )
            {
                violations.Add( $"{path}:{Line( name )}: {ownerName}.{symbol.Name} is forbidden" );
            }
            else if ( !allowUnsafe && GuardedMemberContainers.Contains( ownerName ) && ForbiddenUnsafeMembers.Contains( symbol.Name ) )
            {
                violations.Add( $"{path}:{Line( name )}: {ownerName}.{symbol.Name} is forbidden" );
            }
            else if ( !allowImports && ownerName == "System.Runtime.InteropServices.GCHandle" && symbol.Name == "AddrOfPinnedObject" )
            {
                violations.Add( $"{path}:{Line( name )}: {ownerName}.{symbol.Name} is forbidden" );
            }
            else if ( ownerName == "System.Runtime.InteropServices.Marshal" )
            {
                if ( IsRawMemoryMarshalMember( symbol.Name ) )
                {
                    rawMarshalCounts[path] = rawMarshalCounts.GetValueOrDefault( path ) + 1;
                }
                else if ( !allowImports )
                {
                    violations.Add( $"{path}:{Line( name )}: {ownerName}.{symbol.Name} is forbidden" );
                }
            }
        }
    }

    private static bool IsRawMemoryMarshalMember( string name ) =>
        name.StartsWith( "Read", StringComparison.Ordinal ) ||
        name.StartsWith( "Write", StringComparison.Ordinal ) ||
        name.StartsWith( "PtrToString", StringComparison.Ordinal ) ||
        name is "Copy" or "PtrToStructure" or "StructureToPtr" or "AllocHGlobal" or "GetFunctionPointerForDelegate";

    private static string FullTypeName( INamedTypeSymbol type )
    {
        var ns = type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString( );

        return string.IsNullOrEmpty( ns ) ? type.MetadataName : $"{ns}.{type.MetadataName}";
    }

    private static IEnumerable<(int Line, string Description)> FindUnsafeSyntax( SyntaxNode root )
    {
        foreach ( var token in root.DescendantTokens( ) )
        {
            if ( token.IsKind( SyntaxKind.UnsafeKeyword ) )
            {
                yield return (Line( token ), "unsafe keyword");
            }
        }

        foreach ( var node in root.DescendantNodes( ) )
        {
            if ( node is FixedStatementSyntax or PointerTypeSyntax or FunctionPointerTypeSyntax )
            {
                yield return (Line( node ), node.Kind( ).ToString( ));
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
