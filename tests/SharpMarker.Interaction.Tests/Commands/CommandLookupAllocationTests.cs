using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The toolbar, its popups, menus, palette rows and the boards panel ask for a command and its availability once per control each time they
/// are built. A lookup is by name or id in a dictionary, and a check builds no context on the heap: neither allocates.
/// </summary>
public sealed class CommandLookupAllocationTests( ITestOutputHelper output )
{
    [Fact]
    public void LookingUpEveryCommandByNameAndIdAllocatesNothing( )
    {
        var s = Scenario.Start( );
        var names = s
            .App.Commands.All.SelectMany( command => new[] { command.Name, command.Id.Value } )
            .ToArray( );

        Look( s, names );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        Look( s, names );
        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;

        output.WriteLine( $"{names.Length} lookups: {bytes} bytes" );
        Assert.Equal( 0, bytes );
    }

    [Fact]
    public void ALookupFindsTheCommandThatNamesItFirst( )
    {
        var s = Scenario.Start( );
        foreach ( var command in s.App.Commands.All )
        {
            Assert.Same( s.App.Commands.All.First( item => item.Name == command.Name || item.Id.Value == command.Name ), s.App.Commands.Get( command.Name ) );
            Assert.Same( s.App.Commands.All.First( item => item.Name == command.Id.Value || item.Id.Value == command.Id.Value ),
                s.App.Commands.Get( command.Id.Value ) );
        }

        Assert.ThrowsAny<Exception>( ( ) => s.App.Commands.Get( "no_such_command" ) );
    }

    /// <summary>
    /// Every command in the catalogue, idle and while a stroke is held, as the toolbar, menus and palette ask for them. Boards are made on demand
    /// here, so no check refuses a board slot with a text that names its number, the one refusal whose text is made for it.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CheckingEveryCommandAllocatesNothing( bool stroke )
    {
        var s = Scenario.Start( new AppConfig { Boards = new( ) { AutoCreate = true } } );
        if ( stroke )
        {
            s
                .Press( 300, 300 )
                .Move( 320, 310 );
        }

        var names = s
            .App.Commands.All.Select( command => command.Name )
            .ToArray( );

        Check( s, names );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        Check( s, names );
        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;

        output.WriteLine( $"{names.Length} checks: {bytes} bytes" );
        Assert.Equal( 0, bytes );
    }

    private static void Look( Scenario s, string[] names )
    {
        foreach ( var name in names )
        {
            _ = s.App.Commands.Get( name );
        }
    }

    private static void Check( Scenario s, string[] names )
    {
        foreach ( var name in names )
        {
            _ = s.App.Availability( name );
        }
    }
}
