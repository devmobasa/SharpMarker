using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RouterPrecedenceTests
{
    [Fact]
    public void PressOwnershipUsesClaimsModifiersAndLocalCoordinatesWithoutHoverOrCaptureChanges( )
    {
        var stack = new SurfaceStack( );
        var canvas = new Probe( "canvas" );
        var chrome = new Probe( "toolbar", requiredMods: Modifiers.Shift ) { Shift = new( 200, 200 ), CoordinateScale = 2 };
        var transparent = new Probe( "transparent", SurfaceTraits.HitTransparent );
        stack.Push( canvas );
        stack.Push( chrome );
        stack.Push( transparent );
        var router = new InputRouter( stack );
        router.Route( new PointerMoved( 0, new( 10, 10 ), PointerButtons.None, Modifiers.None ) );
        canvas.Events.Clear( );
        chrome.Events.Clear( );
        var owner = router.PointerOwner;
        var version = stack.Version;

        Assert.Equal( chrome.Id, router.ResolveLeftPressOwner( new( 300, 300 ), Modifiers.Shift ) );
        Assert.Null( router.ResolveLeftPressOwner( new( 300, 300 ), Modifiers.None ) );
        Assert.Equal( canvas.Id, router.ResolveLeftPressOwner( new( 10, 10 ), Modifiers.None ) );
        Assert.Equal( owner, router.PointerOwner );
        Assert.Equal( version, stack.Version );
        Assert.Null( router.Captured );
        Assert.False( router.ButtonsHeld );
        Assert.Empty( canvas.Events );
        Assert.Empty( chrome.Events );
        Assert.Empty( transparent.Events );

        // A query must not replace the actual hover target either.
        router.Route( new PointerMoved( 1, new( 900, 900 ), PointerButtons.None, Modifiers.None ) );
        Assert.Single( canvas.Events, item => item is PointerLeft );
    }

    [Theory]
    [InlineData( SurfaceTraits.Modal )]
    [InlineData( SurfaceTraits.Modal | SurfaceTraits.HitTransparent | SurfaceTraits.DismissOnOutsidePress )]
    public void AModalStopsTheQueryWithoutBeingDismissed( SurfaceTraits traits )
    {
        var stack = new SurfaceStack( );
        var canvas = new Probe( "canvas" );
        var modal = new Probe( "modal", traits );
        stack.Push( canvas );
        stack.Push( modal );
        var router = new InputRouter( stack );
        var version = stack.Version;

        Assert.Equal( modal.Id, router.ResolveLeftPressOwner( new( 900, 900 ), Modifiers.None ) );
        Assert.Equal( version, stack.Version );
        Assert.Empty( modal.Events );
        Assert.Empty( canvas.Events );
    }

    [Fact]
    public void CaptureWinsOverTheClaimWalkEvenWithAModalAboveIt( )
    {
        var stack = new SurfaceStack( );
        var canvas = new Probe( "canvas" );
        stack.Push( canvas );
        var router = new InputRouter( stack );
        router.Route( new PointerButton( 1, new( 10, 10 ), MouseButton.Left, true, Modifiers.None ) );
        stack.Push( new Probe( "modal", SurfaceTraits.Modal ) );

        Assert.Equal( canvas.Id, router.ResolveLeftPressOwner( new( 900, 900 ), Modifiers.Shift ) );
        Assert.Equal( canvas.Id, router.Captured );
        Assert.True( router.ButtonsHeld );
        Assert.Single( canvas.Events );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RetractionClearsCaptureAndLeftWithoutOrphaningTheNextPress( bool releaseBeforeNextPress )
    {
        var stack = new SurfaceStack( );
        var canvas = new Probe( "canvas" );
        stack.Push( canvas );
        var router = new InputRouter( stack );
        router.Route( new PointerButton( 1, new( 10, 10 ), MouseButton.Left, true, Modifiers.None ) );

        Assert.True( router.RetractPress( ).Handled );
        Assert.Null( router.Captured );
        Assert.False( router.ButtonsHeld );
        Assert.Contains( canvas.Events, item => item is InteractionCanceled { Reason: "Press retracted" } );
        canvas.Events.Clear( );
        if ( releaseBeforeNextPress )
        {
            router.Route( new PointerButton( 2, new( 10, 10 ), MouseButton.Left, false, Modifiers.None ) );
            Assert.Empty( canvas.Events );
        }

        router.Route( new PointerButton( 3, new( 10, 10 ), MouseButton.Left, true, Modifiers.None ) );
        Assert.Equal( canvas.Id, router.Captured );
        router.Route( new PointerButton( 4, new( 10, 10 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Equal( 2, canvas.Events.Count );
        Assert.Null( router.Captured );
        Assert.False( router.ButtonsHeld );
    }

    [Fact]
    public void RetractionLeavesOtherHeldButtonsRecorded( )
    {
        var stack = new SurfaceStack( );
        var canvas = new Probe( "canvas" );
        stack.Push( canvas );
        var router = new InputRouter( stack );
        router.Route( new PointerButton( 1, new( 10, 10 ), MouseButton.Left, true, Modifiers.None ) );
        router.Route( new PointerButton( 2, new( 10, 10 ), MouseButton.Right, true, Modifiers.None ) );
        router.RetractPress( );

        Assert.Null( router.Captured );
        Assert.True( router.ButtonsHeld );
        router.Route( new PointerButton( 3, new( 10, 10 ), MouseButton.Right, false, Modifiers.None ) );
        Assert.False( router.ButtonsHeld );
    }
}
