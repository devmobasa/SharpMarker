using Microsoft.CodeAnalysis;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Every public method of the interaction controller that may change something settles, or says with <c>SettlesNothing</c> why it does not. A
/// frame only draws what was settled, so a forgotten settle shows only once a later input settles in its place.
/// </summary>
public sealed class SettleTests
{
    private const string Sample = """
        using System;

        namespace SharpMarker.Interaction.Runtime.Core
        {
            public sealed class Outcome;
        }

        namespace SharpMarker.Interaction.Runtime.Host
        {
            using SharpMarker.Interaction.Runtime.Core;

            public sealed class ExternalCommandResult;

            internal sealed class SettlesNothingAttribute( string reason ) : Attribute
            {
                public string Reason { get; } = reason;
            }

            internal interface ISettling
            {
                void Settle( );
            }

            internal sealed class InteractionRuntime : ISettling
            {
                internal Outcome SettleAfterChange( Outcome result ) => result;

                internal void SettleWithoutOutcome( )
                {
                }

                internal Outcome Run( ) => Finish( );

                private Outcome Finish( ) => SettleAfterChange( new( ) );

                internal void First( ) => Second( );

                internal void Second( ) => Third( );

                private void Third( ) => Fourth( );

                internal void Fourth( ) => SettleWithoutOutcome( );

                public void Settle( ) => SettleWithoutOutcome( );
            }

            internal sealed class Lookalike
            {
                internal void SettleWithoutOutcome( )
                {
                }
            }

            public sealed class InteractionController
            {
                private readonly InteractionRuntime _runtime = new( );

                private readonly Lookalike _lookalike = new( );

                private Action _later;

                {{METHOD}}
            }
        }
        """;

    private static readonly Lazy<IReadOnlyList<SettleRules.EntryPoint>> Controller = new( ( ) =>
        SettleRules.EntryPoints( ProjectModel.Load( ProjectModel.RepositoryRoot( ), "Interaction" ) ) );

    [Fact]
    public void EveryPublicChangeOfTheControllerSettlesOrSaysWhyNot( )
    {
        var forgotten = Controller
            .Value.Where( entry => !entry.Settles && !entry.IsExempt )
            .Select( entry => entry.Method )
            .ToArray( );

        Assert.True( forgotten.Length == 0, $"No settle was found in these methods or up to {SettleRules.DeepestBody} direct calls below them. " +
                                            "One that settles deeper must settle nearer, and only one that needs no settle may carry SettlesNothing: " +
                                            string.Join( ", ", forgotten ) );
    }

    [Fact]
    public void NoMethodThatSettlesSaysItDoesNot( )
    {
        var stale = Controller
            .Value.Where( entry => entry.Settles && entry.IsExempt )
            .Select( entry => entry.Method )
            .ToArray( );

        Assert.True( stale.Length == 0, "These methods settle, so the reason they carry is stale: " + string.Join( ", ", stale ) );
    }

    [Theory]
    [InlineData( "public void Change( ) => _runtime.SettleWithoutOutcome( );" )]
    [InlineData( "public Outcome Change( ) => _runtime.SettleAfterChange( new( ) );" )]
    [InlineData( "public Outcome Change( ) => _runtime.Run( );" )]
    [InlineData( "public (Outcome Result, long Generation) Change( ) => (_runtime.Run( ), 1);" )]
    [InlineData( "public ExternalCommandResult Change( ) { _runtime.Run( ); return new( ); }" )]
    [InlineData( "public void Change( ) => Deeper( ); private void Deeper( ) => _runtime.Fourth( );" )]
    [InlineData( "public void Change( ) => _runtime.Second( );" )]
    public void AMethodThatSettlesItselfOrUpToThreeCallsDownIsFound( string method )
    {
        var entry = Assert.Single( SampleEntryPoints( method ) );

        Assert.True( entry.Settles );
    }

    [Theory]
    [InlineData( "public void Change( ) { }" )]
    [InlineData( "public Outcome Change( ) => new( );" )]
    [InlineData( "public void Change( ) => _later = ( ) => _runtime.SettleWithoutOutcome( );" )]
    [InlineData( "public void Change( ) => _later = _runtime.SettleWithoutOutcome;" )]
    [InlineData( "public void Change( ) { void Later( ) => _runtime.SettleWithoutOutcome( ); _later = Later; }" )]
    [InlineData( "public void Change( ) => ((ISettling) _runtime).Settle( );" )]
    [InlineData( "public void Change( ) => _lookalike.SettleWithoutOutcome( );" )]
    [InlineData( "public void Change( ) => _runtime.First( );" )]
    public void AMethodThatForgetsToSettleOrSettlesLaterOrTooDeepIsFound( string method )
    {
        var entry = Assert.Single( SampleEntryPoints( method ) );

        Assert.False( entry.Settles );
        Assert.False( entry.IsExempt );
    }

    [Theory]
    [InlineData( "[SettlesNothing( \"It keeps a fact.\" )] public void Change( ) { }", false )]
    [InlineData( "[SettlesNothing( \"It kept a fact once.\" )] public void Change( ) => _runtime.SettleWithoutOutcome( );", true )]
    public void AMarkedMethodIsExemptAndStillSaysWhetherItSettles( string method, bool settles )
    {
        var entry = Assert.Single( SampleEntryPoints( method ) );

        Assert.True( entry.IsExempt );
        Assert.Equal( settles, entry.Settles );
    }

    [Theory]
    [InlineData( "internal void Change( ) { }" )]
    [InlineData( "public bool Change( ) => true;" )]
    [InlineData( "public Outcome Change { set { } }" )]
    public void AMethodOutOfScopeIsLeftOut( string member ) => Assert.Empty( SampleEntryPoints( member ) );

    private static IReadOnlyList<SettleRules.EntryPoint> SampleEntryPoints( string member )
    {
        var (compilation, _) = ArchitectureRuleTests.Compile( Sample.Replace( "{{METHOD}}", member, StringComparison.Ordinal ), "Controller.cs" );

        return SettleRules.EntryPoints( compilation );
    }
}
