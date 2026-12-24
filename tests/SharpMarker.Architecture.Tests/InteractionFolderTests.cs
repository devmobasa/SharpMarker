using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SharpMarker.Architecture.Tests;

/// <summary>Folder boundaries are an architecture contract; existing violations may only disappear.</summary>
public sealed class InteractionFolderTests
{
    private static readonly Lazy<InteractionFolderRules.Edge[]> Actual = new( LoadEdges );

    private const string ComponentDeclarations = """
        namespace SharpMarker.Interaction.Runtime.Host
        {
            public struct Component { }
        }

        namespace SharpMarker.Interaction.Runtime.Core
        {
            public interface ISelf<T> { }

            public class Outer<T>
            {
                public class Nested { }
            }

            public unsafe class ComponentBridge
            {
                public (int Count, SharpMarker.Interaction.Runtime.Host.Component Value) Tuple => default;
                public System.Collections.Generic.List<SharpMarker.Interaction.Runtime.Host.Component> Generic => new();
                public SharpMarker.Interaction.Runtime.Host.Component[] Array => [];
                public int AcceptArray(SharpMarker.Interaction.Runtime.Host.Component[] value) => value.Length;
                public (int, System.Collections.Generic.List<SharpMarker.Interaction.Runtime.Host.Component?[]>) Nested => default;
                public SharpMarker.Interaction.Runtime.Host.Component* Pointer => null;
                public SharpMarker.Interaction.Runtime.Host.Component? Optional => null;
                public delegate*<SharpMarker.Interaction.Runtime.Host.Component> Return => null;
                public delegate*<SharpMarker.Interaction.Runtime.Host.Component, void> Parameter => null;
                public Outer<SharpMarker.Interaction.Runtime.Host.Component>.Nested Enclosed => new();
                public (int, System.Collections.Generic.List<int?[]>) Safe => default;
                public T Echo<T>() where T : ISelf<T> => default!;
            }
        }
        """;

    private const string FolderTypes =
        "namespace SharpMarker.Interaction.Runtime.Host { class Other { public const string Key = \"x\"; } } " +
        "namespace SharpMarker.Interaction.Menus { class Other { public const string Key = \"x\"; } } " +
        "namespace SharpMarker.Interaction.Runtime.Core { class Bridge { public SharpMarker.Interaction.Runtime.Host.Other Current => new(); } }";

    [Fact]
    public void InteractionNamespacesMatchTheirFoldersAndUseNoGlobalFeatureImports( )
    {
        var (directory, compilation) = Load( );
        var errors = compilation.SyntaxTrees
            .Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) )
            .SelectMany( tree => InteractionFolderRules.NamespaceViolations( tree, directory ) )
            .ToArray( );

        Assert.True( errors.Length == 0, string.Join( Environment.NewLine, errors ) );
    }

    [Fact]
    public void FeatureFolderDependenciesOnlyShrink( ) => AssertNoneUnlisted( FeatureEdges( ) );

    [Fact]
    public void RemovedFolderDependenciesLeaveTheBaseline( ) => AssertNoneStale( FeatureEdges( ) );

    [Fact]
    public void TheBaseUsesNoFeatureAndNotTheHub( )
    {
        var violations = BaseEdges( )
            .ToArray( );

        Assert.True( violations.Length == 0, FormatBaseViolation( violations ) );
    }

    [Theory]
    [InlineData( "Canvas", "Names" )]
    [InlineData( "Canvas", "Widgets/Inner" )]
    [InlineData( "Names", "Widgets" )]
    public void EveryFolderMayUseTheBase( string folder, string target )
    {
        Assert.Empty( EdgesOfUse( folder, target ) );
    }

    [Theory]
    [InlineData( "Names", "Canvas", true )]
    [InlineData( "Names", "Runtime/Host", true )]
    [InlineData( "Canvas", "Runtime/Host", false )]
    public void UsesOfAFeatureOrTheHubAreEdges( string folder, string target, bool fromBase )
    {
        var edge = Assert.Single( EdgesOfUse( folder, target ) );

        Assert.Equal( new InteractionFolderRules.Edge( folder + "/Probe.cs", "reference", target ), edge );
        Assert.Equal( fromBase, InteractionFolderRules.IsFromBase( edge ) );
    }

    [Theory]
    [InlineData( "using Alias = SharpMarker.Interaction.Runtime.Host.Other; " +
                 "namespace SharpMarker.Interaction.Canvas; class Probe { string Read() => Alias.Key; }", "Runtime/Host" )]
    [InlineData( "namespace SharpMarker.Interaction.Canvas; class Probe { " +
                 "string Read() => global::SharpMarker.Interaction.Menus.Other.Key; }", "Menus" )]
    [InlineData( "namespace SharpMarker.Interaction.Canvas; class Probe { " +
                 "object Read(SharpMarker.Interaction.Runtime.Core.Bridge bridge) => bridge.Current; }", "Runtime/Host" )]
    public void AliasesConstantsAndInferredReceiversCannotHideAFolderDependency( string source, string target )
    {
        var (definitions, _) = ArchitectureRuleTests.Compile( FolderTypes, "/interaction/Runtime/Host/Types.cs" );
        var tree = CSharpSyntaxTree.ParseText( source, path: "/interaction/Canvas/Probe.cs", cancellationToken: TestContext.Current.CancellationToken );
        var compilation = definitions.AddSyntaxTrees( tree );

        Assert.Empty( compilation
            .GetDiagnostics( TestContext.Current.CancellationToken )
            .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error ) );

        var edges = InteractionFolderRules
            .Violations( compilation, tree, "/interaction" )
            .ToArray( );

        Assert.Contains( new InteractionFolderRules.Edge( "Canvas/Probe.cs", "reference", target ), edges );
        Assert.Single( edges );
    }

    [Theory]
    [InlineData( "Tuple" )]
    [InlineData( "Generic" )]
    [InlineData( "Array" )]
    [InlineData( "AcceptArray([])" )]
    [InlineData( "Nested" )]
    [InlineData( "Pointer" )]
    [InlineData( "Optional" )]
    [InlineData( "Return" )]
    [InlineData( "Parameter" )]
    [InlineData( "Enclosed" )]
    public void ComponentTypesCannotHideAHostDependency( string member )
    {
        var (compilation, tree) = CompileComponentProbe( "bridge." + member );
        var edges = InteractionFolderRules
            .Violations( compilation, tree, "/interaction" )
            .ToArray( );

        Assert.Equal( [new InteractionFolderRules.Edge( "Canvas/ComponentProbe.cs", "reference", "Runtime/Host" )], edges );
    }

    [Fact]
    public void FrameworkComponentTypesIntroduceNoFeatureDependency( )
    {
        var (compilation, tree) = CompileComponentProbe( "bridge.Safe" );

        Assert.Empty( InteractionFolderRules.Violations( compilation, tree, "/interaction" ) );
    }

    [Fact]
    public void RecursiveTypeParameterConstraintsTerminateWithoutInventingAnEdge( )
    {
        const string declaration = "unsafe class Probe<T> where T : SharpMarker.Interaction.Runtime.Core.ISelf<T>";
        var (compilation, tree) = CompileComponentProbe( "bridge.Echo<T>()", declaration );

        Assert.Empty( InteractionFolderRules.Violations( compilation, tree, "/interaction" ) );
    }

    [Theory]
    [InlineData( "Canvas", 1 )]
    [InlineData( "Runtime/Core", 2 )]
    [InlineData( "Runtime/Host", 0 )]
    public void OnlyHostConstructsSurfacesIncludingImplicitConstruction( string folder, int expected )
    {
        var name = folder.Replace( '/', '.' );
        var source = "namespace SharpMarker.Interaction.Runtime.Core { interface ISurface {} } " +
                     "namespace SharpMarker.Interaction.Canvas { class Panel : SharpMarker.Interaction.Runtime.Core.ISurface {} } " +
                     "namespace SharpMarker.Interaction." + name + " { class Probe { SharpMarker.Interaction.Canvas.Panel Create() => new(); } }";

        var (compilation, tree) = ArchitectureRuleTests.Compile( source, "/interaction/" + folder + "/Probe.cs" );
        var edges = InteractionFolderRules
            .Violations( compilation, tree, "/interaction" )
            .ToArray( );

        Assert.Equal( expected, edges.Length );
        if ( expected > 0 )
        {
            Assert.Contains( edges, edge => edge.Rule == "construction" && edge.Target == "SharpMarker.Interaction.Canvas.Panel" );
        }
    }

    [Fact]
    public void AGenericFactoryCannotHideSurfaceConstruction( )
    {
        const string source = "namespace SharpMarker.Interaction.Runtime.Core { interface ISurface {} } " +
                              "namespace SharpMarker.Interaction.Canvas { class Probe { T Create<T>() " +
                              "where T : SharpMarker.Interaction.Runtime.Core.ISurface, new() => new T(); } }";

        var (compilation, tree) = ArchitectureRuleTests.Compile( source, "/interaction/Canvas/Probe.cs" );
        var edge = Assert.Single( InteractionFolderRules.Violations( compilation, tree, "/interaction" ) );

        Assert.Equal( new InteractionFolderRules.Edge( "Canvas/Probe.cs", "construction", "T" ), edge );
    }

    [Fact]
    public void OwnTypesCoreDomainAndConfigAreAllowed( )
    {
        const string source = "namespace SharpMarker.Interaction.Runtime.Core { class Value {} } " +
                              "namespace SharpMarker.Domain { class Scene {} } namespace SharpMarker.Config { class Options {} } " +
                              "namespace SharpMarker.Interaction.Canvas { class Other {} class Probe { " +
                              "Other Own = new(); SharpMarker.Interaction.Runtime.Core.Value Core = new(); " +
                              "SharpMarker.Domain.Scene Scene = new(); SharpMarker.Config.Options Options = new(); } }";

        var (compilation, tree) = ArchitectureRuleTests.Compile( source, "/interaction/Canvas/Probe.cs" );

        Assert.Empty( InteractionFolderRules.Violations( compilation, tree, "/interaction" ) );
    }

    [Fact]
    public void ARemovedEdgeIsStaleAndANewEdgeIsUnlisted( )
    {
        var old = new InteractionFolderRules.Edge( "Canvas/Probe.cs", "reference", "Runtime/Host" );
        var added = old with { File = "Canvas/Other.cs" };

        Assert.Equal( [old], InteractionFolderRules.Stale( [added], [old] ) );
        Assert.Equal( [added], InteractionFolderRules.Unlisted( [added], [old] ) );
        Assert.Empty( InteractionFolderRules.Unlisted( [old], [old] ) );
        Assert.Empty( InteractionFolderRules.Stale( [old], [old] ) );
    }

    [Fact]
    public void FlatNamespacesAndGlobalFeatureImportsAreRejected( )
    {
        var (_, tree) = ArchitectureRuleTests.Compile(
            "global using SharpMarker.Interaction; namespace SharpMarker.Interaction; class Probe {}", "/interaction/Canvas/Probe.cs" );

        var errors = InteractionFolderRules.NamespaceViolations( tree, "/interaction" );

        Assert.Equal( 2, errors.Count( ) );
    }

    [Theory]
    [InlineData( "global using global::SharpMarker.Interaction.Canvas;" )]
    [InlineData( "global using Alias = global::SharpMarker.Interaction.Canvas;" )]
    [InlineData( "global using Alias = global::SharpMarker.Interaction.Canvas.Probe;" )]
    [InlineData( "global using static global::SharpMarker.Interaction.Canvas.Imports;" )]
    [InlineData( "global using global /* qualifier */ :: SharpMarker . Interaction . Canvas;" )]
    [InlineData( @"global using global::SharpMarker.\u0049nteraction.Canvas;" )]
    public void QualifiedGlobalImportsCannotHideAFeatureNamespace( string directive )
    {
        var source = directive + " namespace SharpMarker.Interaction.Canvas; class Probe {} static class Imports {}";
        var (_, tree) = ArchitectureRuleTests.Compile( source, "/interaction/Canvas/Probe.cs" );

        Assert.Equal( ["Canvas/Probe.cs: global feature imports hide folder edges"], InteractionFolderRules.NamespaceViolations( tree, "/interaction" ) );
    }

    [Theory]
    [InlineData( "global using global::System;" )]
    [InlineData( "global using Alias = global::System.String;" )]
    public void QualifiedGlobalFrameworkImportsRemainAllowed( string directive )
    {
        var source = directive + " namespace SharpMarker.Interaction.Canvas; class Probe {}";
        var (_, tree) = ArchitectureRuleTests.Compile( source, "/interaction/Canvas/Probe.cs" );

        Assert.Empty( InteractionFolderRules.NamespaceViolations( tree, "/interaction" ) );
    }

    [Theory]
    [InlineData( "Canvas/Probe.cs", "class Probe {}" )]
    [InlineData( "Canvas/Probe.cs", "delegate void Probe();" )]
    [InlineData( "Probe.cs", "class Probe {}" )]
    public void GlobalTypesCannotBypassTheirFolderNamespace( string file, string source )
    {
        var (_, tree) = ArchitectureRuleTests.Compile( source, "/interaction/" + file );

        Assert.Equal( [file + ": type has no folder namespace"], InteractionFolderRules.NamespaceViolations( tree, "/interaction" ) );
    }

    [Fact]
    public void TheRootAssemblyAttributesMayKeepFileLocalNames( )
    {
        var (_, tree) = ArchitectureRuleTests.Compile( "file static class Local {}", "/interaction/AssemblyInfo.cs" );

        Assert.Empty( InteractionFolderRules.NamespaceViolations( tree, "/interaction" ) );
    }

    [Theory]
    [InlineData( "Canvas/Probe.cs", 1 )]
    [InlineData( "Probe.cs", 0 )]
    public void TheProjectRootIsAFolderDependencyAndAllowsItsOwnTypes( string file, int expected )
    {
        const string source = "namespace SharpMarker.Interaction { class Shared {} class Probe { Shared Value; } }";
        var (compilation, tree) = ArchitectureRuleTests.Compile( source, "/interaction/" + file );
        var edges = InteractionFolderRules
            .Violations( compilation, tree, "/interaction" )
            .ToArray( );

        Assert.Equal( expected, edges.Length );
        if ( expected > 0 )
        {
            Assert.Equal( new InteractionFolderRules.Edge( file, "reference", "." ), Assert.Single( edges ) );
        }
    }

    private static IEnumerable<InteractionFolderRules.Edge> BaseEdges( ) => Actual.Value.Where( InteractionFolderRules.IsFromBase );

    private static IEnumerable<InteractionFolderRules.Edge> FeatureEdges( ) => Actual.Value.Where( edge => !InteractionFolderRules.IsFromBase( edge ) );

    private static string FormatBaseViolation( InteractionFolderRules.Edge[] violations )
    {
        const string advice = "Move the small type that the base needs into Runtime/Core, or move this file to its feature.";
        var lines = violations
            .Select( edge => edge.ToString( ) )
            .Append( advice );

        return string.Join( Environment.NewLine, lines );
    }

    private static void AssertNoneUnlisted( IEnumerable<InteractionFolderRules.Edge> actual )
    {
        var baseline = InteractionFolderRules.ReadBaseline( ProjectModel.RepositoryRoot( ) );
        var unlisted = InteractionFolderRules.Unlisted( actual, baseline );

        Assert.True( unlisted.Length == 0, string.Join( Environment.NewLine, unlisted.Select( edge => edge.ToString( ) ) ) );
    }

    private static void AssertNoneStale( IEnumerable<InteractionFolderRules.Edge> actual )
    {
        var baseline = InteractionFolderRules.ReadBaseline( ProjectModel.RepositoryRoot( ) );
        var stale = InteractionFolderRules.Stale( actual, baseline );

        var unique = baseline
            .Distinct( )
            .Count( );

        Assert.Equal( baseline.Length, unique );
        Assert.True( stale.Length == 0, string.Join( Environment.NewLine, stale.Select( edge => edge.ToString( ) ) ) );
    }

    private static InteractionFolderRules.Edge[] EdgesOfUse( string folder, string target )
    {
        var used = "SharpMarker.Interaction." + target.Replace( '/', '.' );
        var source = "namespace " + used + " { class Used {} } " +
                     "namespace SharpMarker.Interaction." + folder + " { class Probe { " + used + ".Used Value = new(); } }";

        var (compilation, tree) = ArchitectureRuleTests.Compile( source, "/interaction/" + folder + "/Probe.cs" );

        return InteractionFolderRules
            .Violations( compilation, tree, "/interaction" )
            .ToArray( );
    }

    private static (string Directory, Compilation Compilation) Load( )
    {
        var root = ProjectModel.RepositoryRoot( );

        return (ProjectModel.ProjectDirectory( root, "Interaction" ), ProjectModel.Load( root, "Interaction" ));
    }

    private static (Compilation Compilation, SyntaxTree Tree) CompileComponentProbe( string expression, string declaration = "unsafe class Probe" )
    {
        var (empty, _) = ArchitectureRuleTests.Compile( "", "/interaction/Empty.cs" );
        var options = ( CSharpCompilationOptions ) empty.Options;
        var definitions = CSharpSyntaxTree.ParseText( ComponentDeclarations, path: "/interaction/Runtime/Core/ComponentBridge.cs",
            cancellationToken: TestContext.Current.CancellationToken );

        var source = "namespace SharpMarker.Interaction.Canvas; " + declaration +
                     " { void Read(SharpMarker.Interaction.Runtime.Core.ComponentBridge bridge) { _ = " + expression + "; } }";
        var tree = CSharpSyntaxTree.ParseText( source, path: "/interaction/Canvas/ComponentProbe.cs",
            cancellationToken: TestContext.Current.CancellationToken );
        var compilation = empty
            .WithOptions( options.WithAllowUnsafe( true ) )
            .AddSyntaxTrees( definitions, tree );

        Assert.Empty( compilation
            .GetDiagnostics( TestContext.Current.CancellationToken )
            .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error ) );

        return (compilation, tree);
    }

    private static InteractionFolderRules.Edge[] LoadEdges( )
    {
        var (directory, compilation) = Load( );

        return compilation.SyntaxTrees
            .Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) )
            .SelectMany( tree => InteractionFolderRules.Violations( compilation, tree, directory ) )
            .Distinct( )
            .OrderBy( edge => edge.ToString( ), StringComparer.Ordinal )
            .ToArray( );
    }
}
