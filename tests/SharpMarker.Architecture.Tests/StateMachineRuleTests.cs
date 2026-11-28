using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SharpMarker.Architecture.Tests;

/// <summary>What the state machine rules find and what they count as a write, shown on small sources of a made-up project.</summary>
public sealed class StateMachineRuleTests
{
    private const string Root = "/repository";

    private const string Project = "Demo";

    private const string Machines = """
        namespace Demo;

        internal enum DoorState { Open, Closed }

        internal enum KeyMode { Up, Down }

        internal enum Colour { Red, Blue }

        internal enum Light { Off, On }

        internal enum LightEvent { Pressed }

        internal static class LightTable
        {
            internal static Light After( Light light, LightEvent change ) => light == Light.Off ? Light.On : Light.Off;
        }

        internal abstract record Lamp
        {
            internal sealed record Dark : Lamp;

            internal static (Lamp Next, int Told) After( Lamp lamp ) => (lamp, 0);
        }

        internal sealed record Reading( int Value )
        {
            internal static Reading After( Reading reading ) => reading;
        }

        internal sealed class Holder
        {
            private DoorState _door;

            private Colour _colour;
        }
        """;

    private const string Writes = """
        using System.Threading;

        namespace Demo;

        internal enum DoorState { Open, Closed }

        internal abstract record Phase
        {
            internal sealed record Idle : Phase;
        }

        internal sealed record Entry( DoorState State );

        internal sealed class Options
        {
            public DoorState State { get; set; }
        }

        internal sealed class Holder
        {
            private DoorState _door;

            private Phase _phase = new Phase.Idle( );

            private Entry _entry = new( DoorState.Open );

            internal void Close( ) => _door = DoorState.Closed;

            internal void Swap( ) => Interlocked.Exchange( ref _phase, new Phase.Idle( ) );

            internal Phase Peek( ) => Volatile.Read( ref _phase );

            internal void Reopen( ) => _entry = _entry with { State = DoorState.Open };

            internal Options Defaults( ) => new( ) { State = DoorState.Closed };
        }
        """;

    [Fact]
    public void AMachineIsFoundByItsNameWhenAFieldHoldsItOrByAStaticAfterWhateverItsName( )
    {
        var compilation = Compile( Machines );

        var found = StateMachineRules
            .Machines( Root, Project, compilation )
            .Select( machine => machine.Name )
            .Order( StringComparer.Ordinal );

        Assert.Equal( ["Demo.DoorState", "Demo.Lamp", "Demo.Light"], found );
    }

    [Fact]
    public void AnAssignmentAWithMemberAnInterlockedRefAndAnOutAreWritesAndAVolatileReadAndAnObjectInitializerAreNot( )
    {
        var compilation = Compile( Writes );
        var machines = new HashSet<string>( ["Demo.DoorState", "Demo.Phase"], StringComparer.Ordinal );

        var writes = StateMachineRules
            .Assignments( Root, Project, compilation, machines )
            .Select( assignment => assignment.Machine )
            .Order( StringComparer.Ordinal );

        Assert.Equal( ["Demo.DoorState", "Demo.DoorState", "Demo.Phase"], writes );
    }

    private static CSharpCompilation Compile( string source )
    {
        var path = Path.Combine( ProjectModel.ProjectDirectory( Root, Project ), "Source.cs" );
        var tree = CSharpSyntaxTree.ParseText( source, path: path );
        var references = (( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!)
            .Split( Path.PathSeparator )
            .Select( assembly => MetadataReference.CreateFromFile( assembly ) );

        var compilation = CSharpCompilation.Create( Project, [tree], references, new( OutputKind.DynamicallyLinkedLibrary ) );
        var errors = compilation
            .GetDiagnostics( )
            .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error );

        Assert.Empty( errors );

        return compilation;
    }
}
