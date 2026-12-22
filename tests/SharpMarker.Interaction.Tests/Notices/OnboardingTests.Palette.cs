using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The ways the overlay points to the command palette after the tour: the status line, its tips and what it says on hiding the toolbar.</summary>
public sealed partial class OnboardingTests
{
    private const int PaletteHintOpens = 5;

    private static AppConfig NoHelpKey => new( )
    {
        Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( new( "present.toggle-help" ), [] )
    };

    [Fact]
    public void TheStatusLineSuggestsThePaletteUntilItHasBeenFound( )
    {
        var s = Coached( );

        Assert.Contains( "Ctrl+K Commands", StatusText( s ), StringComparison.Ordinal );

        for ( var open = 0; open < PaletteHintOpens; open++ )
        {
            s.Command( CommandNames.OpenCommandPalette ).Key( TestKeys.Escape );
        }

        Assert.DoesNotContain( "Ctrl+K Commands", StatusText( s ), StringComparison.Ordinal );
        Assert.Contains( s.Effects.OfType<SaveOnboarding>( ), save => save.Document.PaletteOpens == PaletteHintOpens );
    }

    /// <summary>
    /// A tour replayed before the saved state arrives keeps the palette opens the state counted, together with those counted since, so the
    /// hint does not come back.
    /// </summary>
    [Fact]
    public void ATourReplayedBeforeTheStateArrivedKeepsItsPaletteOpens( )
    {
        var s = Scenario.Start( size: Screen );
        s.Command( CommandNames.ReplayTour ).Command( CommandNames.OpenCommandPalette ).Key( TestKeys.Escape );

        var arrived = s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed, PaletteOpens = PaletteHintOpens - 1 } );

        var saved = Assert.Single( arrived.Effects.OfType<SaveOnboarding>( ) ).Document;
        Assert.Equal( PaletteHintOpens, saved.PaletteOpens );
    }

    /// <summary>The palette opens counted before the saved state arrives are added to the state's, so the hint does not come back.</summary>
    [Fact]
    public void PaletteOpensCountedBeforeTheStateArrivedAreKept( )
    {
        var s = Scenario.Start( size: Screen );
        s.Command( CommandNames.OpenCommandPalette ).Key( TestKeys.Escape );

        var arrived = s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed, PaletteOpens = PaletteHintOpens - 1 } );

        var saved = Assert.Single( arrived.Effects.OfType<SaveOnboarding>( ) ).Document;
        Assert.Equal( PaletteHintOpens, saved.PaletteOpens );
        Assert.DoesNotContain( "Ctrl+K Commands", StatusText( s ), StringComparison.Ordinal );
    }

    [Fact]
    public void TheHintOpensThePalette( )
    {
        var s = Coached( );

        Click( s, StatusPart( s, StatusAction.Palette ) );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
    }

    /// <summary>Someone who ran a command from the palette has found the palette, so a tip to use it would tell them nothing.</summary>
    [Fact]
    public void RunningACommandFromThePaletteSuggestsNoPalette( )
    {
        var s = Coached( );
        s.App.ApplyConfiguration( NoHelpKey );

        for ( var run = 0; run < 3; run++ )
        {
            s.Command( CommandNames.OpenCommandPalette ).Text( "Help" ).Key( TestKeys.Enter ).Key( TestKeys.Escape );
        }

        Assert.Null( Tip( s ) );
    }

    /// <summary>With no key for the palette either, there is nothing to suggest.</summary>
    [Fact]
    public void WithNoKeyForEitherThereIsNoTip( )
    {
        var s = Coached( );
        for ( var run = 0; run < 3; run++ )
        {
            Click( s, StatusPart( s, StatusAction.Help ) );
            if ( run < 2 )
            {
                s.Key( TestKeys.Escape );
            }
        }

        s.App.ApplyConfiguration( new AppConfig
        {
            Keybindings = NoHelpKey.Keybindings.Add( new( "input.open-command-palette" ), [] )
        } );

        s.Key( TestKeys.Escape );

        Assert.Null( Tip( s ) );
    }

    /// <summary>Help's header keeps a way to the palette in view however far the list has scrolled.</summary>
    [Fact]
    public void TheHelpHeaderOpensThePalette( )
    {
        var s = Scenario.Start( size: Screen ).Command( CommandNames.ToggleHelp );
        var button = s
            .App.Build( )
            .Single( node => node.Key.Owner == "help:search" );

        Assert.Equal( "Open command palette…  Ctrl+K", (( WidgetVisual ) button.Payload).Label );

        var center = button.Bounds.Center;
        s.Press( center.X, center.Y ).Release( );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
    }

    /// <summary>Help lists only what has a key, so what it cannot find is handed to the palette with the same words.</summary>
    [Fact]
    public void EnterHandsAMissToThePalette( )
    {
        const string Missing = "No shortcuts match · Enter searches all commands · Backspace";
        var s = Scenario.Start( ).Command( CommandNames.ToggleHelp ).Text( "zzqq" );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: Missing } );

        s.Key( TestKeys.Enter );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Contains( s.App.Build( ), node => node.Payload is InlineTextFieldVisual { Text: "zzqq" } );
    }

    [Fact]
    public void HidingTheToolbarSaysWhereEverythingIs( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ToggleToolbar );

        Assert.Equal( "Toolbar hidden. Everything is still in the palette: Ctrl+K", ResultButtonTests.Message( s ) );
    }

    private static string StatusText( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<StatusVisual>( )
        .Single( )
        .Text;
}
