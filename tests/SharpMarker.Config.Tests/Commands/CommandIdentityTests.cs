using System.Reflection;

namespace SharpMarker.Config.Tests;

/// <summary>
/// A command has two stored identities: configuration files keep its id (keybindings, the toolbar's hidden and order lists), and the daemon
/// protocol, the command line and Wayscriber-compatible bindings keep its name. Both tables stay, and the specification row is the one place
/// that pairs them: each id (as <see cref="CommandId"/> reads it) and each name constant belongs to exactly one row, so no id is left without
/// its name or with two.
/// </summary>
public sealed class CommandIdentityTests
{
    [Fact]
    public void EveryIdConstantIsTheIdOfExactlyOneCommand( )
    {
        var ids = Constants( typeof( CommandIds ) );
        Assert.NotEmpty( ids );
        foreach ( var id in ids )
        {
            Assert.Single( CommandSpecifications.All, command => command.Id == new CommandId( id ) );
        }
    }

    [Fact]
    public void EveryNameConstantIsTheNameOfExactlyOneCommand( )
    {
        var names = Constants( typeof( CommandNames ) );
        Assert.NotEmpty( names );
        foreach ( var name in names )
        {
            Assert.Single( CommandSpecifications.All, command => command.Name == name );
        }
    }

    private static string[] Constants( Type table ) => table
        .GetFields( BindingFlags.Public | BindingFlags.Static )
        .Where( field => field is { IsLiteral: true } && field.FieldType == typeof( string ) )
        .Select( field => ( string ) field.GetRawConstantValue( )! )
        .ToArray( );
}
