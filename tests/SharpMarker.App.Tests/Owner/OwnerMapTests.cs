using System.Reflection;
using SharpMarker.App;

namespace SharpMarker.App.Tests;

/// <summary>
/// Every concrete Interaction effect and every concrete owner result has exactly one owner in <see cref="OwnerMap"/>, and the map names
/// no other type. A new effect with no Linux owner fails here, rather than telling a user "feature unavailable" the first time someone
/// chooses it.
/// </summary>
public sealed class OwnerMapTests
{
    [Fact]
    public void EveryConcreteEffectHasExactlyOneOwner( )
    {
        var effects = ConcreteTypes( typeof( Effect ), typeof( Effect ).Assembly );

        Assert.Empty( Names( effects.Except( OwnerMap.Effects.Keys ) ) );
        Assert.Empty( Names( OwnerMap.Effects.Keys.Except( effects ) ) );
    }

    [Fact]
    public void EveryConcreteOwnerResultHasExactlyOneOwner( )
    {
        var results = ConcreteTypes( typeof( OwnerResult ), typeof( OwnerResult ).Assembly, typeof( ActiveApplication ).Assembly );

        Assert.Empty( Names( results.Except( OwnerMap.Results.Keys ) ) );
        Assert.Empty( Names( OwnerMap.Results.Keys.Except( results ) ) );
    }

    /// <summary>The types of the given assemblies that can be made and are <paramref name="root"/> or derive from it.</summary>
    private static Type[] ConcreteTypes( Type root, params Assembly[] assemblies ) =>
    [
        .. assemblies
            .SelectMany( assembly => assembly.GetTypes( ) )
            .Where( type => !type.IsAbstract && root.IsAssignableFrom( type ) )
    ];

    private static IEnumerable<string> Names( IEnumerable<Type> types ) => types
        .Select( type => type.Name )
        .Order( );
}
