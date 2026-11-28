using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>Wayscriber's page keys, chosen from the session's desktop names as Wayscriber does; PageUp and PageDown nudge a selection.</summary>
public sealed class PageNavigationKeysTests
{
    [Theory]
    [InlineData( "GNOME", null, null, true )]
    [InlineData( null, null, "ubuntu", true )]
    [InlineData( "ubuntu:GNOME", "ubuntu", "ubuntu", true )]
    [InlineData( null, "gnome-xorg", null, true )]
    [InlineData( "Hyprland", "hyprland", "hyprland", false )]
    [InlineData( "KDE", null, "plasma", false )]
    [InlineData( null, null, null, false )]
    public void GnomeAndUbuntuSessionsPreferControlArrows( string? current, string? session, string? desktop, bool expected ) =>
        Assert.Equal( expected, PageNavigationKeys.PrefersControlArrows( [current, session, desktop] ) );

    [Fact]
    public void EachDesktopUsesWayscribersPageKeys( )
    {
        Assert.Equal( ["Ctrl+Alt+Left", "Ctrl+Alt+PageUp"], PageNavigationKeys.Previous( false ) );
        Assert.Equal( ["Ctrl+Alt+Right", "Ctrl+Alt+PageDown"], PageNavigationKeys.Next( false ) );
        Assert.Equal( ["Ctrl+Left", "Ctrl+PageUp"], PageNavigationKeys.Previous( true ) );
        Assert.Equal( ["Ctrl+Right", "Ctrl+PageDown"], PageNavigationKeys.Next( true ) );
    }

    [Fact]
    public void ThePageCommandsUseThisSessionsKeys( )
    {
        var previous = CommandSpecifications.All.Single( command => command.Name == "previous_scene" );
        var next = CommandSpecifications.All.Single( command => command.Name == "next_scene" );

        Assert.Equal( PageNavigationKeys.CurrentPrevious, previous.DefaultBindings );
        Assert.Equal( PageNavigationKeys.CurrentNext, next.DefaultBindings );
    }
}
