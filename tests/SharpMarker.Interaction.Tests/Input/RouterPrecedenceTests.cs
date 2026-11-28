using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RouterPrecedenceTests
{
    [Fact]
    public void CapturedSliderGetsEscapeBeforeTypedTextAndRemovalConsumesOrphanRelease( )
    {
        var stack = new SurfaceStack( );
        var canvas = new Probe( "canvas" );
        var text = new Probe( "text" );
        var slider = new Probe( "toolbar" );
        stack.Push( canvas );
        stack.Push( text );
        stack.Push( slider );
        var router = new InputRouter( stack );
        router.Route( new PointerButton( 1, new( 10, 10 ), MouseButton.Left, true, Modifiers.None ) );
        var escape = new KeyEvent( 2, KeyCode.Escape, "", true, false, Modifiers.None );
        router.Route( escape );
        Assert.Contains( escape, slider.Events );
        Assert.DoesNotContain( escape, text.Events );
        stack.Remove( slider.Id );
        Assert.Contains( slider.Events, item => item is InteractionCanceled );
        Assert.Null( router.ResolveLeftPressOwner( new( 10, 10 ), Modifiers.None ) );
        router.Route( new PointerButton( 3, new( 90, 90 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Empty( canvas.Events );
        Assert.Null( router.Captured );
    }

    [Fact]
    public void ModalStopsOutsideScrollAndPressAndPaletteWinsOverMenuAndToolbar( )
    {
        var stack = new SurfaceStack( );
        var toolbar = new Probe( "toolbar" );
        var menu = new Probe( "menu" );
        var palette = new Probe( "palette" );
        stack.Push( new Probe( "canvas" ) );
        stack.Push( toolbar );
        stack.Push( menu );
        stack.Push( palette );
        var router = new InputRouter( stack );
        router.Route( new Scrolled( 1, new( 900, 900 ), ScrollAxis.Vertical, 1, ScrollSource.Wheel, Modifiers.None ) );
        Assert.Empty( toolbar.Events );
        Assert.Empty( menu.Events );
        router.Route( new PointerButton( 2, new( 900, 900 ), MouseButton.Left, true, Modifiers.None ) );
        Assert.False( stack.Contains( palette.Id ) );
        Assert.Empty( menu.Events );
    }

    [Fact]
    public void NonModalHoverAlsoReachesCanvasButModalHoverDoesNot( )
    {
        var stack = new SurfaceStack( );
        var canvas = new Probe( "canvas" );
        stack.Push( canvas );
        stack.Push( new Probe( "toolbar" ) );
        var router = new InputRouter( stack );
        router.Route( new PointerMoved( 1, new( 10, 10 ), PointerButtons.None, Modifiers.None ) );
        Assert.Single( canvas.Events );
        stack.Push( new Probe( "picker" ) );
        router.Route( new PointerMoved( 2, new( 10, 10 ), PointerButtons.None, Modifiers.None ) );
        Assert.Single( canvas.Events );
    }

    [Fact]
    public void ASurfaceThatLimitsShortcutsLimitsThemWhereverItSitsInTheStack( )
    {
        var stack = new SurfaceStack( );
        stack.Push( new Probe( "canvas" ) );
        var router = new InputRouter( stack );
        var marked = CommandSpecifications.ById[new( "present.toggle-help" )];
        var unmarked = CommandSpecifications.ById[new( "style.increase-thickness" )];

        Assert.False( router.LimitsShortcuts );
        Assert.True( router.AllowsShortcut( unmarked ) );

        stack.Push( new LimitingProbe( "help" ) );
        stack.Push( new Probe( "palette" ) );

        Assert.True( router.LimitsShortcuts );
        Assert.True( router.AllowsShortcut( marked ) );
        Assert.False( router.AllowsShortcut( unmarked ) );
    }

    [Fact]
    public void TheTopmostGuardTakesAnInputBeforeTheCaptureOrAnySurfaceSeesIt( )
    {
        var stack = new SurfaceStack( );
        var canvas = new Probe( "canvas" );
        var lower = new GuardProbe( "playback", 25 );
        var upper = new GuardProbe( "tour", 26 );
        stack.Push( canvas );
        stack.Push( upper );
        stack.Push( lower );
        var router = new InputRouter( stack );
        router.Route( new PointerButton( 1, new( 10, 10 ), MouseButton.Left, true, Modifiers.None ) );
        var escape = new KeyEvent( 2, KeyCode.Escape, "", true, false, Modifiers.Shift );

        Assert.Equal( canvas.Id, router.Captured );
        Assert.True( router.IsGuarded( escape ) );
        Assert.Empty( upper.Taken );
        Assert.Empty( lower.Taken );
        Assert.Same( Outcome.Consumed, router.Guard( escape ) );
        Assert.Equal( [escape], upper.Taken );
        Assert.Empty( lower.Taken );

        upper.Takes = false;

        Assert.Same( Outcome.Consumed, router.Guard( escape ) );
        Assert.Equal( [escape], lower.Taken );

        lower.Takes = false;

        Assert.False( router.IsGuarded( escape ) );
        Assert.Null( router.Guard( escape ) );
        Assert.DoesNotContain( canvas.Events, item => item is KeyEvent );
    }

    /// <summary>A surface that takes inputs in the router's first row while it says so, as a playback's guard or the tour card do.</summary>
    private sealed class GuardProbe( string name, int order ) : ISurface
    {
        public SurfaceId Id { get; } = new( name );

        public SurfaceTraits Traits => SurfaceTraits.HitTransparent;

        public int StackOrder => order;

        public bool WantsKeys => false;

        public bool Takes { get; set; } = true;

        public List<InputEvent> Taken { get; } = [];

        public bool GuardsInput( InputEvent input ) => Takes;

        public Outcome? Guard( InputEvent input )
        {
            if ( !GuardsInput( input ) )
            {
                return null;
            }

            Taken.Add( input );

            return Outcome.Consumed;
        }

        public bool Contains( Point2 point ) => false;

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

        public Outcome Handle( InputEvent input ) => Outcome.Ignored;

        public void Build( DisplayListBuilder builder, LayoutContext layout )
        {
        }

        public long? NextDeadline( long now ) => null;
    }

    /// <summary>A surface that, like Help, lets only the commands marked for it run as shortcuts while it is open.</summary>
    private sealed class LimitingProbe( string name ) : ISurface
    {
        public SurfaceId Id { get; } = new( name );

        public SurfaceTraits Traits => SurfaceTraits.None;

        public bool WantsKeys => false;

        public bool LimitsShortcuts => true;

        public bool AllowsShortcut( CommandSpecification command ) => command.AllowWhenHelpVisible;

        public bool Contains( Point2 point ) => false;

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

        public Outcome Handle( InputEvent input ) => Outcome.Ignored;

        public void Build( DisplayListBuilder builder, LayoutContext layout )
        {
        }

        public long? NextDeadline( long now ) => null;
    }

    private sealed class Probe( string name, SurfaceTraits? traits = null, Modifiers? requiredMods = null ) : ISurface
    {
        public SurfaceId Id { get; } = new( name );

        public SurfaceTraits Traits => traits ?? SurfaceTraits.AcceptsKeys |
                                       SurfaceTraits.AcceptsText |
                                       (name is "canvas" or "text" or "properties" or "toolbar"
                                           ? SurfaceTraits.None
                                           : SurfaceTraits.Modal | SurfaceTraits.DismissOnOutsidePress);

        public bool WantsKeys => true;

        public List<InputEvent> Events { get; } = [];

        public Vector2 Shift { get; init; }

        public float CoordinateScale { get; init; } = 1;

        public bool Contains( Point2 point ) => point is { X: >= 0 and < 100, Y: >= 0 and < 100 };

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point ) ? Claim.Capture : Claim.None;

        public Claim ClaimPointer( Point2 point, MouseButton? button, Modifiers mods ) =>
            requiredMods is null || requiredMods == mods ? ClaimPointer( point, button ) : Claim.None;

        public Outcome Handle( InputEvent input )
        {
            Events.Add( input );

            return Outcome.Consumed;
        }

        public void Build( DisplayListBuilder builder, LayoutContext layout )
        {
        }

        public long? NextDeadline( long now ) => null;
    }
}
