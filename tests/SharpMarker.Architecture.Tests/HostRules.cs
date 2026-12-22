using System.Globalization;
using Microsoft.CodeAnalysis;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// The macOS and Windows hosts under <c>spikes/</c> follow the rules of the Linux app: the projects they may reference, no clock but an
/// injected one, no graphics library or process of their own, and shape kinds only in Kinds and Painters. They also report failures through
/// <c>PreviewFailures</c>, since an installed app has no console. What broke these rules when they came is listed in the baseline, which may
/// only shrink.
/// </summary>
internal static class HostRules
{
    internal const string BaselineFile = "tests/SharpMarker.Architecture.Tests/Baselines/host-rules.tsv";

    private const string Prefix = "SharpMarker.";

    /// <summary>A host has the app's layer, so the frameworks forbidden to the app are forbidden to it.</summary>
    private const string RulesOf = "App";

    /// <summary>The projects each host may reference, and the assemblies it may show its internals to.</summary>
    internal static readonly IReadOnlyDictionary<string, Host> Hosts = new Dictionary<string, Host>
    {
        [ProjectModel.DesktopPreview] = new( ["Foundation", "Domain", "Config", "Interaction", "Rendering", "Services"],
            ["DesktopPreview.Mac", "DesktopPreview.Tests", "DesktopPreview.Mac.Tests", "WindowsProof", "WindowsProof.Tests"] ),
        [ProjectModel.DesktopPreviewMac] = new(
            ["Foundation", "Domain", "Config", "Interaction", "Rendering", "Services", "DesktopPreview", "Platform.Mac"], ["DesktopPreview.Mac.Tests"] ),
        [ProjectModel.WindowsProof] = new( ["Foundation", "Domain", "Config", "Interaction", "Rendering", "Services", "DesktopPreview"],
            ["WindowsProof.Tests"] ),
        [ProjectModel.WindowsLauncher] = new( ["Foundation", "Config"], ["WindowsProof.Tests"] )
    };

    /// <summary>Where a host process starts: the only files that choose the system clock for what they build.</summary>
    private static readonly string[] CompositionRoots =
    [
        "spikes/DesktopPreview.Mac/PreviewApplication.cs",
        "spikes/DesktopPreview.Mac/Program.cs",
        "spikes/WindowsLauncher/Program.cs",
        "spikes/WindowsProof/ProofApplication.cs",
        "spikes/WindowsProof/Program.cs"
    ];

    /// <summary>
    /// The files that may write to standard error: the programs, the checks that a developer or CI runs from a console, and the fallback of
    /// the failure reports.
    /// </summary>
    private static readonly string[] ErrorWriters =
    [
        "spikes/DesktopPreview.Mac/PreviewLaunchCheck.cs",
        "spikes/DesktopPreview.Mac/PreviewStartupProbe.cs",
        "spikes/DesktopPreview.Mac/Program.cs",
        "spikes/DesktopPreview/PreviewFailures.cs",
        "spikes/WindowsLauncher/Program.cs",
        "spikes/WindowsProof/ProofApplication.cs",
        "spikes/WindowsProof/Program.cs"
    ];

    internal sealed record Host( string[] References, string[] Grants );

    /// <summary>One rule that a file breaks, and on how many of its lines.</summary>
    internal sealed record Finding( string Path, string Rule, int Lines )
    {
        public override string ToString( ) => string.Create( CultureInfo.InvariantCulture, $"{Path}\t{Rule}\t{Lines}" );

        internal static Finding Parse( string row )
        {
            var parts = row.Split( '\t' );

            return new( parts[0], parts[1], int.Parse( parts[2], CultureInfo.InvariantCulture ) );
        }
    }

    internal static Finding[] Baseline( string root ) => File
        .ReadAllLines( Path.Combine( root, BaselineFile ) )
        .Where( line => line.Length > 0 )
        .Select( Finding.Parse )
        .ToArray( );

    internal static IEnumerable<string> ReferenceViolations( string host, IEnumerable<string> references ) => references
        .Where( reference => reference.StartsWith( Prefix, StringComparison.Ordinal ) && !Hosts[host].References.Contains( reference[Prefix.Length..] ) )
        .Select( reference => $"{host} must not reference {reference}" );

    internal static IEnumerable<string> GrantViolations( string host, IEnumerable<string> grants ) => grants
        .Where( grant => !Hosts[host].Grants.Contains( grant[Prefix.Length..] ) )
        .Select( grant => $"{host} must not show its internals to {grant}" );

    /// <summary>What a handwritten file does against the rules; <paramref name="path"/> is its path in the repository.</summary>
    internal static IEnumerable<Finding> SourceFindings( string host, Compilation compilation, SyntaxTree tree, string path )
    {
        var model = compilation.GetSemanticModel( tree );
        var broken = tree
            .GetRoot( )
            .DescendantNodes( )
            .SelectMany( node => BrokenRules( host, compilation, model, node, path ).Select( rule => (Rule: rule, Line: LineOf( node )) ) );

        return broken
            .GroupBy( found => found.Rule, found => found.Line, StringComparer.Ordinal )
            .Select( group => new Finding( path, group.Key, group.Distinct( ).Count( ) ) );
    }

    private static IEnumerable<string> BrokenRules( string host, Compilation compilation, SemanticModel model, SyntaxNode node, string path )
    {
        var symbol = model.GetSymbolInfo( node ).Symbol;
        var type = symbol as INamedTypeSymbol ?? symbol?.ContainingType;
        if ( type is not null && ArchitectureRules.IsForbidden( RulesOf, type.ToDisplayString( ) ) )
        {
            yield return $"uses {type.OriginalDefinition.ToDisplayString( )}";
        }

        if ( type is not null && IsUnreferencedLayer( host, compilation, type ) )
        {
            yield return $"uses {type.OriginalDefinition.ToDisplayString( )} from a project it may not reference";
        }

        if ( symbol is not null && ClockAccessRules.IsClockRead( symbol ) && !CompositionRoots.Contains( path ) )
        {
            yield return $"reads {symbol.ToDisplayString( )}";
        }

        if ( ClockAccessRules.SystemTimer( model, node ) is { } timer )
        {
            yield return $"waits on the system clock with {timer.ContainingType.Name}.{timer.Name}";
        }

        if ( IsStandardError( symbol ) && !ErrorWriters.Contains( path ) )
        {
            yield return "writes to standard error";
        }

        foreach ( var shape in ArchitectureRules.ClassifiedShapes( node, model ) )
        {
            yield return $"classifies {shape.Name}";
        }
    }

    private static bool IsUnreferencedLayer( string host, Compilation compilation, INamedTypeSymbol type )
    {
        var owner = type.ContainingAssembly?.Name;

        return owner is not null && owner != compilation.AssemblyName && ReferenceViolations( host, [owner] ).Any( );
    }

    private static bool IsStandardError( ISymbol? symbol ) =>
        symbol is IPropertySymbol { Name: "Error" } property && property.ContainingType.ToDisplayString( ) == "System.Console";

    private static int LineOf( SyntaxNode node ) => node
        .GetLocation( )
        .GetLineSpan( )
        .StartLinePosition.Line;
}
