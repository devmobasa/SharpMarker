using SharpMarker.Domain;
using SharpMarker.Interaction.Widgets;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The review's buttons act on the release over the button that was pressed, and the pointer says what a drag of the crop would do.</summary>
public sealed class ReviewPointerTests
{
    /// <summary>In from the crop's edge, past the reach of its grips.</summary>
    private const float Inside = 40;

    [Fact]
    public void APressThatSlidesOffItsButtonDoesNothing( )
    {
        var s = RegionReviewTests.Review( );
        var copy = Button( s, "copy" ).Bounds.Center;

        s.Press( copy.X, copy.Y );
        Assert.True( Visual( s, "copy" ).Pressed );
        Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
        s.Move( copy.X, 5 ).Release( );

        Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
        Assert.False( Visual( s, "copy" ).Pressed );
        s.Press( copy.X, copy.Y ).Release( );
        Assert.Single( s.Effects.OfType<DeliverReview>( ) );
    }

    [Fact]
    public void ACanceledPressDoesNothing( )
    {
        var s = RegionReviewTests.Review( );
        var close = Button( s, "cancel" ).Bounds.Center;

        s.Press( close.X, close.Y ).Send( new InteractionCanceled( 0, "Test" ) ).Release( );

        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
    }

    [Theory]
    [InlineData( 0f, 0.5f, "ew-resize" )]
    [InlineData( 1f, 0.5f, "ew-resize" )]
    [InlineData( 0.5f, 0f, "ns-resize" )]
    [InlineData( 0.5f, 1f, "ns-resize" )]
    [InlineData( 0f, 0f, "nwse-resize" )]
    [InlineData( 1f, 1f, "nwse-resize" )]
    [InlineData( 1f, 0f, "nesw-resize" )]
    [InlineData( 0f, 1f, "nesw-resize" )]
    [InlineData( 0.5f, 0.5f, "move" )]
    public void EachGripOfTheCropHasItsPointer( float across, float down, string expected )
    {
        var s = RegionReviewTests.Review( );
        var crop = Crop( s );

        s.Move( crop.Left + crop.Width * across, crop.Top + crop.Height * down );

        Assert.Equal( expected, Shape( s ) );
    }

    [Fact]
    public void ADragKeepsThePointerOfItsGripAndAButtonHasThePlainOne( )
    {
        var s = RegionReviewTests.Review( );
        var crop = Crop( s );
        var copy = Button( s, "copy" ).Bounds.Center;

        s.Press( crop.Left, crop.Center.Y ).Move( crop.Left + Inside, crop.Center.Y ).Move( crop.Center.X, crop.Top + Inside );
        Assert.Equal( "ew-resize", Shape( s ) );
        s.Release( ).Move( copy.X, copy.Y );

        Assert.Equal( "default", Shape( s ) );
    }

    [Fact]
    public void AnArmedCutHasACrosshairOnTheCapture( )
    {
        var s = RegionReviewTests.Review( ).Key( TestKeys.X );
        var crop = Crop( s );

        s.Move( crop.Center.X, crop.Center.Y );
        Assert.Equal( "crosshair", Shape( s ) );
        s.Move( crop.Center.X, 5 );

        Assert.Equal( "default", Shape( s ) );
    }

    [Fact]
    public void WhatTurnsOnAndOffIsACheckboxAndOnlyTheDefaultIsAccented( )
    {
        var s = RegionReviewTests.Review( ).Key( TestKeys.X );

        var looks = new[] { "copy", "save", "both", "board", "cancel", "cut", "undo", "redo", "reset", "include drawings" }
            .Select( name => (Name: name, Visual: Visual( s, name )) )
            .ToArray( );

        Assert.Equal( ["cut", "include drawings"], looks.Where( item => item.Visual.Look == WidgetLook.Check ).Select( item => item.Name ) );
        Assert.Equal( ["both"], looks.Where( item => item.Visual is { Look: WidgetLook.Pill, Checked: true } ).Select( item => item.Name ) );
        Assert.True( Visual( s, "cut" ).Checked );
        Assert.Equal( WidgetLook.Pill, Visual( s, "cut:plate" ).Look );
    }

    private static DisplayNode Button( Scenario s, string name ) => s.App.Build( ).Single( node => node.Key.Owner == "review:" + name );

    private static WidgetVisual Visual( Scenario s, string name ) => Assert.IsType<WidgetVisual>( Button( s, name ).Payload );

    private static Rect2 Crop( Scenario s ) => Assert.IsType<ReviewVisual>( Button( s, "image" ).Payload ).CropBounds;

    private static string Shape( Scenario s ) => s.Effects.OfType<SetCursor>( ).Last( ).Shape;
}
