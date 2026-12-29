using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Wayscriber.Architecture.Tests;

/// <summary>
/// Prevents new types from taking the whole <c>InteractionRuntime</c> and limits interfaces implemented by at most one class or struct.
/// </summary>
public sealed class RuntimeReceiverTests
{
    private const int OneClassInterfaceLimit = 94;

    private static readonly Lazy<CSharpCompilation> Interaction = new( LoadInteraction );

    [Fact]
    public void RuntimeReceiversOnlyShrink( )
    {
        var baseline = RuntimeReceiverRules.ReadBaseline( ProjectModel.RepositoryRoot( ) );
        var actual = RuntimeReceiverRules.Receivers( Interaction.Value );
        var unlisted = RuntimeReceiverRules.Unlisted( actual, baseline );
        const string advice = "New types must take only the collaborators they use instead of InteractionRuntime. " +
                              "Pass narrow dependencies, or if an exception is required add the type to " + RuntimeReceiverRules.BaselineFile +
                              " with the reason in the commit message.";

        Assert.True( unlisted.Length == 0, string.Join( Environment.NewLine, unlisted.Append( advice ) ) );
    }

    [Fact]
    public void RemovedRuntimeReceiversLeaveTheBaseline( )
    {
        var baseline = RuntimeReceiverRules.ReadBaseline( ProjectModel.RepositoryRoot( ) );
        var actual = RuntimeReceiverRules.Receivers( Interaction.Value );
        var stale = RuntimeReceiverRules.Stale( actual, baseline );

        var unique = baseline
            .Distinct( StringComparer.Ordinal )
            .Count( );

        Assert.True( baseline.Length == unique,
            "Duplicate rows found in " + RuntimeReceiverRules.BaselineFile + ". Remove duplicate entries and re-run Wayscriber.Architecture.Tests." );

        const string advice = "Remove these stale rows from " + RuntimeReceiverRules.BaselineFile +
                              " because those types no longer receive InteractionRuntime, then re-run Wayscriber.Architecture.Tests.";

        Assert.True( stale.Length == 0, string.Join( Environment.NewLine, stale.Append( advice ) ) );
    }

    [Fact]
    public void OneClassInterfacesStayWithinLimit( )
    {
        var interfaces = RuntimeReceiverRules.OneClassInterfaces( Interaction.Value );
        var message = $"{interfaces.Length} interfaces have at most one implementing class or struct (limit {OneClassInterfaceLimit}):" +
                      $"{Environment.NewLine}{string.Join( Environment.NewLine, interfaces )}{Environment.NewLine}" +
                      "Add an interface only when at least two classes or structs implement it. Inline the single-implementation interface, or raise " +
                      "OneClassInterfaceLimit in tests/Wayscriber.Architecture.Tests/RuntimeReceiverTests.cs with the reason in the commit message.";

        Assert.True( interfaces.Length <= OneClassInterfaceLimit, message );
    }

    [Fact]
    public void SyntheticReceiversDetectAllowedKindsAndIgnoreFieldsAndRuntimeItself( )
    {
        const string source = """
            namespace Wayscriber.Interaction.Runtime.Host
            {
                public class InteractionRuntime
                {
                    public void SelfMethod(InteractionRuntime other) { }
                }
            }

            namespace Sample
            {
                using Wayscriber.Interaction.Runtime.Host;

                public class PrimaryReceiver(InteractionRuntime runtime)
                {
                    private readonly InteractionRuntime _runtime = runtime;
                }

                public static class StaticMethodReceiver
                {
                    public static void Run(InteractionRuntime runtime) { }
                }

                public class FieldOnly
                {
                    public InteractionRuntime? Runtime;
                    public InteractionRuntime? Property { get; set; }
                }

                public class LocalFunctionReceiver
                {
                    public void Outer()
                    {
                        void Inner(InteractionRuntime runtime) { }
                        _ = (System.Action<InteractionRuntime>)Inner;
                    }
                }

                public delegate void RuntimeCallback(InteractionRuntime runtime);

                public class OuterContainer
                {
                    public class NestedReceiver
                    {
                        public NestedReceiver(InteractionRuntime runtime) { }
                    }
                }
            }
            """;

        var compilation = Compile( source );
        var receivers = RuntimeReceiverRules.Receivers( compilation );

        Assert.Equal(
            [
                "Sample.LocalFunctionReceiver",
                "Sample.OuterContainer.NestedReceiver",
                "Sample.PrimaryReceiver",
                "Sample.RuntimeCallback",
                "Sample.StaticMethodReceiver"
            ],
            receivers );
    }

    [Fact]
    public void SyntheticOneClassInterfacesHandleInheritanceGenericsAndInterfaces( )
    {
        const string source = """
            namespace Sample
            {
                public interface ITwoDirect { }
                public class DirectA : ITwoDirect { }
                public class DirectB : ITwoDirect { }

                public interface IOneDirect { }
                public class OnlyDirect : IOneDirect { }

                public interface IBaseNeed { }
                public interface ISubNeed : IBaseNeed { }
                public class OnlySub : ISubNeed { }

                public interface IFromBase { }
                public class BaseImplementer : IFromBase { }
                public class DerivedImplementer : BaseImplementer { }

                public interface IOneViaInterface { }
                public interface ISecondInterface : IOneViaInterface { }
                public class SingleViaInterface : ISecondInterface { }

                public interface ITwoViaInterface { }
                public interface ISharedSecondInterface : ITwoViaInterface { }
                public class ViaInterfaceA : ISharedSecondInterface { }
                public class ViaInterfaceB : ISharedSecondInterface { }

                public interface IZeroImplementers { }

                public interface IGenericTwo<T> { }
                public class GenericImplA : IGenericTwo<int> { }
                public class GenericImplB : IGenericTwo<string> { }

                public interface IGenericSameClass<T> { }
                public class GenericBoth : IGenericSameClass<int>, IGenericSameClass<string> { }
            }
            """;

        var compilation = Compile( source );
        var oneClass = RuntimeReceiverRules.OneClassInterfaces( compilation );

        Assert.Equal(
            [
                "Sample.IBaseNeed",
                "Sample.IGenericSameClass<T>",
                "Sample.IOneDirect",
                "Sample.IOneViaInterface",
                "Sample.ISecondInterface",
                "Sample.ISubNeed",
                "Sample.IZeroImplementers"
            ],
            oneClass );
    }

    private static CSharpCompilation LoadInteraction( ) => ProjectModel.Load( ProjectModel.RepositoryRoot( ), "Interaction" );

    private static CSharpCompilation Compile( string source )
    {
        var tree = CSharpSyntaxTree.ParseText( source, path: "/synthetic/Probe.cs", cancellationToken: TestContext.Current.CancellationToken );
        var references = new[] { MetadataReference.CreateFromFile( typeof( object ).Assembly.Location ) };

        var options = new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary );
        var compilation = CSharpCompilation.Create( "SyntheticProbe", [tree], references, options );

        Assert.Empty( compilation
            .GetDiagnostics( TestContext.Current.CancellationToken )
            .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error ) );

        return compilation;
    }
}
