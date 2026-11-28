using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ColorPickerInteractionTests
{
    [Fact]
    public void PickerFitsBetweenToolbarAndStatusInANarrowViewport( )
    {
        var s = Scenario.Start( size: new( 400, 600 ) );
        s.App.OpenColorPicker( );
        var nodes = s.App.Build( );
        var toolbarBottom = nodes
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) )
            .Max( node => node.Bounds.Bottom );

        var picker = nodes.Single( node => node.Key.Owner == "picker" ).Bounds;

        Assert.True( picker.Top >= toolbarBottom + 8 );
        Assert.True( picker.Bottom <= 568 );

        // The picker's preferred 500 units do not fit here, so it takes the free area's whole height and its rows share it.
        Assert.Equal( 454, picker.Height );
    }

    [Fact]
    public void PickerDragRetainsStaticActionNodesAndNamesItsEmptyRecents( )
    {
        var s = Scenario.Start( );
        s.App.OpenColorPicker( );
        var initial = s.App.Build( );
        Assert.Contains( initial, node => node.Payload is WidgetVisual { Label: "No recent colours" } );
        var before = initial.Single( node => node.Key.Owner == "picker:copy" );
        var square = new PickerRegions( initial.Single( node => node.Key.Owner == "picker" )
            .Bounds ).Wheel;

        s
            .Press( square.Center.X, square.Center.Y )
            .Move( square.Center.X + 20, square.Center.Y + 20 );

        Assert.Same( before, s
            .App.Build( )
            .Single( node => node.Key.Owner == "picker:copy" ) );
    }

    [Fact]
    public void PickerHasClickableCopyPasteSampleAndRecentColors( )
    {
        var s = Scenario.Start( session: Session.Create( ) with { RecentColors = [new( 20, 30, 40 )] } );
        s.App.OpenColorPicker( );
        var frame = s.App.Build( );
        foreach ( var key in new[] { "picker:copy", "picker:paste", "picker:sample", "picker:recent:0" } )
        {
            Assert.Contains( frame, node => node.Key.Owner == key );
        }

        var copy = frame.Single( node => node.Key.Owner == "picker:copy" );
        s
            .Press( copy.Bounds.Center.X, copy.Bounds.Center.Y )
            .Release( );

        Assert.Contains( s.Effects, effect => effect is ClipboardWrite );
    }

    [Theory]
    [InlineData( "picker:revert", false )]
    [InlineData( "picker:done", true )]
    public void PickerFooterButtonsRevertInRedOrKeepTheColourInGreen( string key, bool keeps )
    {
        var s = Scenario.Start( );
        var original = s.Session.Tools.StyleFor( s.Session.Tools.CurrentTool ).Stroke;

        s.App.OpenColorPicker( );
        var swatch = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( "picker:palette:", StringComparison.Ordinal ) &&
                            node.Payload is WidgetVisual { Color: { } color } &&
                            color != original );

        var chosen = (( WidgetVisual ) swatch.Payload).Color!.Value;
        s
            .Press( swatch.Bounds.Center.X, swatch.Bounds.Center.Y )
            .Release( );

        var button = s
            .App.Build( )
            .Single( node => node.Key.Owner == key );

        var visual = Assert.IsType<WidgetVisual>( button.Payload );
        Assert.Equal( (WidgetLook.Pill, !keeps, keeps), (visual.Look, visual.Destructive, visual.Positive) );
        s
            .Press( button.Bounds.Center.X, button.Bounds.Center.Y )
            .Release( );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "picker" );
        Assert.Equal( keeps ? chosen : original, s.Session.Tools.StyleFor( s.Session.Tools.CurrentTool )
            .Stroke );
    }

    [Fact]
    public void PickerCanReplaceHexAndOffersTheCurrentPalette( )
    {
        var s = Scenario.Start( );
        Click( s, "toolbar:picker" );
        s
            .Key( TestKeys.CtrlA )
            .Text( "#25A0E8" );

        Assert.Equal( new Rgba( 37, 160, 232 ), s.App.State.PreviewTools!.StyleFor( Tool.Pen )
            .Stroke );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "picker:hex" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "picker:palette:0" );
        s.Key( TestKeys.Escape );
        Assert.Null( s.App.State.PreviewTools );
    }

    [Fact]
    public void HueRemainsChosenWhileTheColourIsBlack( )
    {
        var s = Scenario.Start( );
        Click( s, "toolbar:picker" );
        s
            .Key( TestKeys.CtrlA )
            .Text( "#000000" );

        var bounds = s
            .App.Build( )
            .Single( node => node.Key.Owner == "picker" ).Bounds;

        var regions = new PickerRegions( bounds );
        Slide( s, regions.Track( PickerSlider.Hue ), 0.6f );
        Slide( s, regions.Track( PickerSlider.Lightness ), 0.6f );
        Slide( s, regions.Track( PickerSlider.Chroma ), 1 );

        var colour = s.App.State.PreviewTools!.StyleFor( Tool.Pen ).Stroke;

        Assert.InRange( Oklch.FromRgba( colour ).Hue, 214, 218 );
    }

    private static void Slide( Scenario s, Rect2 track, float fraction ) => s
        .Press( track.Left + track.Width * fraction, track.Center.Y )
        .Release( );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PickerPreviewUpdatesTheToolbarChipWithoutChangingSavedTools( bool existingInk )
    {
        var s = Scenario.Start( );
        if ( existingInk )
        {
            s
                .Press( 300, 200 )
                .Move( 350, 250 )
                .Release( );
        }

        var saved = s.Session.Tools;
        Click( s, "toolbar:picker" );
        s
            .Key( TestKeys.CtrlA )
            .Text( "#25A0E8" );

        Assert.Same( saved, s.Session.Tools );
        var chip = Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:picker" )
            .Payload );

        Assert.Equal( new Rgba( 37, 160, 232 ), chip.Color );
        s.Key( TestKeys.Escape );
        chip = Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:picker" )
            .Payload );

        Assert.Equal( saved.StyleFor( Tool.Pen )
            .Stroke, chip.Color );
    }

    [Fact]
    public void FocusLossClosesThePickerAndRestoresItsPreview( )
    {
        var s = Scenario.Start( );
        var saved = s.Session.Tools;
        Click( s, "toolbar:picker" );
        s
            .Key( TestKeys.CtrlA )
            .Text( "#25A0E8" );

        s.Send( new FocusChanged( 1, true, true, false ) );
        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Null( s.App.State.PreviewTools );
        Assert.Same( saved, s.Session.Tools );
    }

    /// <summary>
    /// Closing the picker cancels the paste it started, so a colour the clipboard read brings back afterwards is dropped as stale, without a
    /// notice that the clipboard holds no colour.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AColourPasteThatArrivesAfterThePickerClosedIsDroppedQuietly( bool focusLoss )
    {
        var s = Scenario.Start( );
        var saved = s.Session.Tools;
        Click( s, "toolbar:picker" );
        s.Key( TestKeys.CtrlV );
        var paste = Assert.Single( s.Effects.OfType<ColorClipboardRead>( ) );
        if ( focusLoss )
        {
            s.Send( new FocusChanged( 1, true, true, false ) );
        }
        else
        {
            s.Key( TestKeys.Escape );
        }

        s.Complete( paste, "#336699" );

        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Null( s.App.State.Notices.Text );
        Assert.Same( saved, s.Session.Tools );
    }

    private static void Click( Scenario s, string owner )
    {
        var node = s
            .App.Build( )
            .Single( item => item.Key.Owner == owner );

        s
            .Press( node.Bounds.Center.X, node.Bounds.Center.Y )
            .Release( );
    }
}
