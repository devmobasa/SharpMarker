using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The palette opens above its place and lands there on four thrusters, which then cut out while their smoke clears. It takes keys
/// and clicks where it is drawn throughout, never leaves the free area, and opens in place when the animation is off.
/// </summary>
public sealed class PaletteLandingTests
{
    /// <summary>Long enough after opening for the landing, smoke included, to have ended.</summary>
    private const int LandedMs = 1100;

    [Fact]
    public void ThePaletteSinksIntoItsPlaceAndItsThrustersGoOnceTheSmokeClears( )
    {
        var s = Open( );
        var place = Settled( ).Bounds.Top;

        var tops = new List<float>( );
        for ( var step = 0; step <= 30; step++ )
        {
            tops.Add( Field( s )
                .Bounds.Top );

            Assert.Equal( 4, Thrusters( s )!.Jets.Length );
            s.Advance( 16 );
        }

        Assert.Equal( place - 56, tops[0] );
        Assert.Equal( tops.Order( ), tops );
        Assert.Equal( place, tops[^1] );
        Assert.True( tops[7] - tops[0] > tops[^1] - tops[^8], "The panel slows as it lands." );

        s.Advance( LandedMs - 31 * 16 );

        Assert.Equal( place, Field( s )
            .Bounds.Top );

        Assert.Null( Thrusters( s ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "palette-landing" );
    }

    [Fact]
    public void TheFlamesBurnWhileItFallsAndAreOutBeforeTheSmokeHasCleared( )
    {
        var s = Open( );

        Assert.All( Thrusters( s )!.Jets, jet => Assert.True( jet is { Flame: > 10, Glow: 1 } ) );
        s.Advance( 300 );
        Assert.All( Thrusters( s )!.Jets, jet => Assert.True( jet is { Flame: > 10, Glow: 1 } ) );
        Assert.NotEmpty( Thrusters( s )!.Puffs );
        s.Advance( 400 );
        Assert.All( Thrusters( s )!.Jets, jet => Assert.Equal( 0, jet.Flame ) );
        Assert.Contains( Thrusters( s )!.Puffs, puff => puff.Alpha > 0.01f );
    }

    [Fact]
    public void ItsFramesComeDueEverySixteenMillisecondsFromWhenItOpenedUntilItEnds( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: new( 1920, 1080 ) );
        Assert.Null( s.App.NextDelay( ) );

        s.Command( CommandNames.OpenCommandPalette );
        Assert.Equal( TimeSpan.FromMilliseconds( 16 ), s.App.NextDelay( ) );

        // Asked again later, the same frame is nearer rather than another 16 ms away, so a loop that only waits for it wakes.
        s.Advance( 10 );
        Assert.Equal( TimeSpan.FromMilliseconds( 6 ), s.App.NextDelay( ) );
        s.Advance( 6 );
        Assert.Equal( TimeSpan.FromMilliseconds( 16 ), s.App.NextDelay( ) );

        // The last frame comes as the landing ends, 1080 ms after it opened, and removes the thrusters.
        s.Advance( 1075 - 16 );
        Assert.Equal( TimeSpan.FromMilliseconds( 5 ), s.App.NextDelay( ) );
        s.Advance( 5 );
        Assert.Null( s.App.NextDelay( ) );
        Assert.Null( Thrusters( s ) );
    }

    [Fact]
    public void AFrameStaysDueUntilATickTakesIt( )
    {
        // The owner loop asks before it sends a tick, so the frame it waited for must be due, not moved on to the next step.
        var s = Open( )
            .Wait( 20 );

        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );
        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );

        s.Advance( 0 );
        Assert.Equal( TimeSpan.FromMilliseconds( 12 ), s.App.NextDelay( ) );
    }

    [Fact]
    public void TheSameMomentAlwaysLooksTheSame( )
    {
        var s = Open( )
            .Advance( 250 );

        var first = Thrusters( s )!;
        var second = Thrusters( s )!;

        Assert.NotSame( first, second );
        Assert.Equal( first, second );
    }

    [Fact]
    public void TheSmokeAndNozzlesStayInsideWhatTheLandingRepaints( )
    {
        var s = Open( );
        for ( var step = 0; step < 70; step++ )
        {
            var landing = s
                .App.Build( )
                .Single( node => node.Key.Owner == "palette-landing" );

            var visual = Assert.IsType<ThrustersVisual>( landing.Payload );
            Assert.All( visual.Puffs, puff =>
            {
                Assert.InRange( puff.Center.X - puff.Radius, landing.Bounds.Left, landing.Bounds.Right );
                Assert.InRange( puff.Center.X + puff.Radius, landing.Bounds.Left, landing.Bounds.Right );
                Assert.InRange( puff.Center.Y + puff.Radius, landing.Bounds.Top, landing.Bounds.Bottom );
            } );

            // Each nozzle rises 24 px above its mouth, and its light falls 168 px below it.
            Assert.All( visual.Jets, jet => Assert.True( jet.Mouth.Y - 24 >= landing.Bounds.Top && jet.Mouth.Y + 168 <= landing.Bounds.Bottom ) );
            s.Advance( 15 );
        }
    }

    [Fact]
    public void TheSmokeIsDrawnUnderTheChromeAndThePanel( )
    {
        var frame = Open( )
            .Advance( 200 )
            .App.Build( );

        var landing = frame.IndexOf( frame.Single( node => node.Key.Owner == "palette-landing" ) );

        Assert.Equal( NodeLayer.Presentation, frame[landing].Key.Layer );
        Assert.All( frame.Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) || node.Key.Owner == "palette:panel" ),
            node => Assert.True( frame.IndexOf( node ) > landing, node.Key.Owner ) );
    }

    [Fact]
    public void ItsNozzlesStayBelowTheToolbarWhileItLands( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette );

        var toolbar = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) );

        var free = toolbar.Max( node => node.Bounds.Bottom ) + 8;
        for ( var step = 0; step < 30; step++ )
        {
            // Each top nozzle rises 24 px above its mouth.
            Assert.All( Thrusters( s )!.Jets.Take( 2 ), jet => Assert.True( jet.Mouth.Y - 24 >= free, $"{jet.Mouth.Y - 24} above {free}" ) );
            Assert.True( Field( s )
                             .Bounds.Top >=
                         free );

            s.Advance( 16 );
        }
    }

    [Fact]
    public void ItTakesTypingAndEnterWhileItLands( )
    {
        var s = Open( )
            .Text( "rectangle tool" )
            .Key( TestKeys.Enter );

        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
    }

    [Fact]
    public void AClickPicksTheRowDrawnUnderThePointerWhileItLands( )
    {
        var s = Open( )
            .Text( "line" )
            .Advance( 100 );

        var rows = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command } )
            .ToArray( );

        var second = rows[1];
        var label = Assert.IsType<WidgetVisual>( second.Payload ).Label;

        // The panel is still well above its place, by more than half a row, so its place's row would be another.
        Assert.True( Settled( "line" )
                         .Bounds.Top -
                     Field( s )
                         .Bounds.Top >
                     16 );

        s
            .Press( second.Bounds.Center.X, second.Bounds.Center.Y )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Advance( LandedMs );

        var recent = Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command } )
            .Payload );

        Assert.Equal( (label == "Shape Pen tool" ? "Return to pen" : label, null), (recent.Label, recent.Detail) );
    }

    [Fact]
    public void ASlowClickPicksTheRowItBeganOnWhileThePanelMovesOn( )
    {
        var s = Open( )
            .Text( "line" )
            .Advance( 40 );

        var second = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command } )
            .ElementAt( 1 );

        var label = Assert.IsType<WidgetVisual>( second.Payload ).Label;

        var before = Field( s ).Bounds.Top;

        // The panel sinks by more than half a row while the button is held.
        s
            .Press( second.Bounds.Center.X, second.Bounds.Center.Y )
            .Advance( 120 );

        Assert.True( Field( s )
                         .Bounds.Top -
                     before >
                     16 );

        s.Release( );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Advance( LandedMs );

        var recent = Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command } )
            .Payload );

        Assert.Equal( (label == "Shape Pen tool" ? "Return to pen" : label, null), (recent.Label, recent.Detail) );
    }

    [Fact]
    public void EscapeClosesItMidAir( )
    {
        var s = Open( )
            .Advance( 120 )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( TestNodeNames.Palette, StringComparison.Ordinal ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void WithoutRoomAboveItThePaletteHoversInPlaceOnItsThrusters( )
    {
        var s = Scenario
            .Start( size: new( 400, 300 ) )
            .Command( CommandNames.OpenCommandPalette );

        var place = Settled( size: new( 400, 300 ) ).Bounds.Top;

        Assert.Equal( place, Field( s )
            .Bounds.Top );

        Assert.NotNull( Thrusters( s ) );
        var landing = s
            .App.Build( )
            .Single( node => node.Key.Owner == "palette-landing" ).Bounds;

        Assert.True( landing is { Left: >= 0, Top: >= 0, Right: <= 400, Bottom: <= 300 } );
    }

    [Fact]
    public void TurnedOffThePaletteOpensInPlace( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( new AppConfig { Overlay = new( ) { AnimatePalette = false } } ), size: new( 1920, 1080 ) )
            .Command( CommandNames.OpenCommandPalette );

        Assert.Equal( Settled( )
            .Bounds.Top, Field( s )
            .Bounds.Top );

        Assert.Null( Thrusters( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void OnlyThePaletteLands( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ), size: new( 1920, 1080 ) )
            .Command( CommandNames.ToggleHelp );

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        Assert.Null( Thrusters( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    /// <summary>By default a big engine lands the panel on legs, and the blast runs along its bottom edge past the corners.</summary>
    [Fact]
    public void ThePaletteLandsOnABigEngineAndLegsWithABlast( )
    {
        var s = OpenAsUsual( ).Advance( 300 );
        var jets = Thrusters( s )!.Jets;

        Assert.Equal( 5, jets.Length );
        Assert.True( jets[^1].Flame > jets[0].Flame * 3 );
        Assert.Equal( Field( s ).Bounds.Center.X, jets[^1].Mouth.X, 0 );

        s.Advance( 540 );

        Assert.Contains( Thrusters( s )!.Puffs, puff => puff.Center.X < Field( s ).Bounds.Left );
    }

    /// <summary>Big rockets keeps the four, made large, with the same legs and blast.</summary>
    [Fact]
    public void BigRocketsMakesTheFourLarge( )
    {
        var s = Landing( PaletteLandingStyle.BigRockets ).Advance( 300 );
        var jets = Thrusters( s )!.Jets;

        Assert.Equal( 4, jets.Length );
        Assert.All( jets, jet => Assert.True( jet.Scale > 1 ) );
    }

    /// <summary>The legs come out for touchdown and fold away, and the panel settles onto them and ends exactly in its place.</summary>
    [Fact]
    public void TheLegsComeOutForTouchdownAndGo( )
    {
        var s = OpenAsUsual( ).Advance( 100 );

        Assert.Equal( 0, Thrusters( s )!.Legs!.Value.Open );

        s.Advance( 370 );

        Assert.Equal( 1, Thrusters( s )!.Legs!.Value.Open );

        s.Advance( 530 );

        Assert.Equal( 0, Thrusters( s )!.Legs!.Value.Open );
        Assert.Equal( Settled( ).Bounds.Top, Field( s ).Bounds.Top );
    }

    /// <summary>Palette landing lists all four. Each row lands the palette that way as it is reached, and only Enter keeps it.</summary>
    [Fact]
    public void EachRowOfPaletteLandingShowsItself( )
    {
        var s = OpenAsUsual( ).Advance( LandedMs ).Text( "Palette landing" ).Key( TestKeys.Enter );

        Assert.Null( Thrusters( s ) );

        s.Key( TestKeys.Up );

        Assert.NotNull( Thrusters( s ) );
        Assert.Equal( 4, Thrusters( s )!.Jets.Length );
        Assert.Null( Thrusters( s )!.Legs );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        s.Key( TestKeys.Enter );

        Assert.Equal( PaletteLandingStyle.Classic, s.App.State.Config.Overlay.PaletteLanding );
        Assert.True( s.App.State.Config.Overlay.AnimatePalette );
    }

    [Fact]
    public void EscapeBackFromLandingStopsItsPreview( )
    {
        var s = OpenAsUsual( ).Advance( LandedMs ).Text( "Palette landing" ).Key( TestKeys.Enter ).Key( TestKeys.Up );
        Assert.NotNull( Thrusters( s ) );

        s.Key( TestKeys.Escape );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Null( Thrusters( s ) );
    }

    /// <summary>Off, the first row, keeps the style chosen for when landing is turned on again.</summary>
    [Fact]
    public void OffStopsTheLandingAndKeepsTheStyle( )
    {
        var s = OpenAsUsual( ).Advance( LandedMs ).Text( "Palette landing" ).Key( TestKeys.Enter ).Key( TestKeys.Up ).Key( TestKeys.Up ).Key( TestKeys.Enter );

        Assert.False( s.App.State.Config.Overlay.AnimatePalette );
        Assert.Equal( PaletteLandingStyle.Rocket, s.App.State.Config.Overlay.PaletteLanding );
    }

    /// <summary>A click lands on the row where it is drawn, even in the moment the panel settles onto its legs.</summary>
    [Fact]
    public void ARowTakesAClickWhereItIsDrawnWhileThePanelSettles( )
    {
        var s = OpenAsUsual( ).Advance( 545 );
        var settled = Settled( ).Bounds.Top;
        var shown = Field( s ).Bounds.Top;

        Assert.True( shown > settled, "The panel should be pressed down past its place at this moment" );

        var top = s
            .App.Build( )
            .First( node => node.Payload is WidgetVisual { Label: "Copy text from screen" } )
            .Bounds;

        s.Press( top.Center.X, top.Bottom - 1 ).Release( );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Contains( s.Effects, effect => effect.GetType( ).Name.Contains( "Capture", StringComparison.Ordinal ) );
    }

    /// <summary>What a landing draws stays inside the area it asks for, or the composer would cut the engine and its light off.</summary>
    [Theory]
    [InlineData( PaletteLandingStyle.Rocket )]
    [InlineData( PaletteLandingStyle.BigRockets )]
    public void TheBigEnginesFitTheirBounds( PaletteLandingStyle style )
    {
        var s = Landing( style );
        var bounds = s
            .App.Build( )
            .Single( node => node.Payload is ThrustersVisual )
            .Bounds;

        foreach ( var jet in Thrusters( s )!.Jets )
        {
            Assert.True( jet.Mouth.Y - 24 * jet.Scale >= bounds.Top, $"A nozzle stands above {bounds.Top}" );
            Assert.True( jet.Mouth.Y + 168 * MathF.Sqrt( jet.Scale ) <= bounds.Bottom, $"The light falls past {bounds.Bottom}" );
            Assert.True( jet.Mouth.X - 46 * jet.Scale >= bounds.Left, $"The light passes {bounds.Left}" );
        }
    }

    /// <summary>The palette as it first opens, on the landing it starts with.</summary>
    private static Scenario OpenAsUsual( ) => Scenario
        .Start( Scenario.StillToolbar( ), size: new( 1920, 1080 ) )
        .Command( CommandNames.OpenCommandPalette );

    /// <summary>The palette on the classic landing, which the tests of what every landing does use.</summary>
    private static Scenario Open( ) => Landing( PaletteLandingStyle.Classic );

    private static Scenario Landing( PaletteLandingStyle style ) => Scenario
        .Start( Scenario.StillToolbar( new AppConfig { Overlay = new( ) { PaletteLanding = style } } ), size: new( 1920, 1080 ) )
        .Command( CommandNames.OpenCommandPalette );

    /// <summary>The search field where it settles, from the same palette opened with the animation off.</summary>
    private static DisplayNode Settled( string query = "", Size2? size = null )
    {
        var s = Scenario
            .Start( new AppConfig { Overlay = new( ) { AnimatePalette = false } }, size: size ?? new( 1920, 1080 ) )
            .Command( CommandNames.OpenCommandPalette );

        if ( query.Length > 0 )
        {
            s.Text( query );
        }

        return Field( s );
    }

    /// <summary>The search field's plate, centred in the panel's header.</summary>
    private static DisplayNode Field( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == "palette:field" );

    private static ThrustersVisual? Thrusters( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<ThrustersVisual>( )
        .SingleOrDefault( );
}
