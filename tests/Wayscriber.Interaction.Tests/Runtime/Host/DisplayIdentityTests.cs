using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

public sealed class DisplayIdentityTests
{
    [Theory]
    [InlineData( "Click points · a newer message" )]
    public void CancelingAPolygonOnlyClearsItsOwnNotice( string text )
    {
        var scenario = Scenario.Start( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 250 )
            .Release( );

        scenario.App.Tell( text );
        scenario.Key( TestKeys.Backspace );

        Assert.Equal( text, scenario.App.State.Notices.Text );
        Assert.Empty( scenario.Scene.Shapes );
    }

    [Theory]
    [InlineData( "Passthrough · a newer failure", "Passthrough · a newer failure · Passthrough off" )]
    public void LeavingPassthroughOnlyReplacesItsOwnNotice( string text, string expected )
    {
        var scenario = Scenario.Start( );
        scenario.App.PassthroughSupported = true;
        scenario.Command( CommandNames.TogglePassthrough );
        scenario.App.Tell( text );
        scenario.App.OpenColorPicker( );

        Assert.False( scenario.App.Passthrough );
        Assert.Equal( expected, scenario.App.State.Notices.Text );
    }

    [Fact]
    public void QuietPassthroughEntryPreservesTheIdentityOfItsEarlierNotice( )
    {
        var scenario = Scenario.Start( new AppConfig { Passthrough = new( ) { Notice = false } } );
        scenario.Command( CommandNames.TogglePassthrough );
        const string refusal = "Passthrough needs a layer-shell compositor";
        Assert.Equal( refusal, scenario.App.State.Notices.Text );

        scenario.App.PassthroughSupported = true;
        scenario.Command( CommandNames.TogglePassthrough );
        Assert.Equal( refusal, scenario.App.State.Notices.Text );

        scenario.App.OpenColorPicker( );

        Assert.False( scenario.App.Passthrough );
        Assert.Null( scenario.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( "Screen frozen · Go live, Escape or Ctrl+Shift+T returns to the live screen" )]
    public void ReleasingAFreezeOnlyClearsItsOwnNotice( string text )
    {
        var scenario = Scenario.Start( ).Command( CommandNames.ToggleFreeze );
        var capture = Assert.Single( scenario.Effects.OfType<CaptureBackground>( ) );
        scenario.Complete( capture, new FrozenCaptured( scenario.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );
        scenario.App.Tell( text );
        scenario.App.ResizeViewport( new( 900, 650 ) );

        Assert.Null( scenario.App.State.Viewport.Frozen );
        Assert.Equal( text, scenario.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( PasteOrigin.Clipboard, "Different history label", "Pasted 1 object" )]
    [InlineData( PasteOrigin.ImageFile, "Paste", "Existing feedback" )]
    public void PasteFeedbackUsesTheOriginInsteadOfTheHistoryLabel( PasteOrigin origin, string label, string expected )
    {
        var scenario = Scenario.Start( ).Command( CommandNames.PasteShapes );
        var request = Assert.Single( scenario.Effects.OfType<ReadPaste>( ) );
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Size = new( 100, 50 ),
            Style = scenario.Session.Tools.StyleFor( Tool.Rectangle )
        };

        scenario.App.Tell( "Existing feedback" );
        scenario.Complete( request, new PastedShapes( scenario.Scene.Id, [shape], [], "objects", label, Origin: origin ) );

        Assert.Single( scenario.Scene.Shapes );
        Assert.Equal( expected, scenario.App.State.Notices.Text );
        Assert.Equal( label, Assert.Single( scenario.Session.Histories[scenario.Scene.Id].Undo ).Label );
    }

    [Fact]
    public void CommandAvailabilityUsesTheCategoryId( )
    {
        var scenario = Scenario.Start( );
        var edit = scenario.App.Commands.Get( CommandNames.DeleteSelected ) with { Category = "Different category" };
        var context = new CommandContext( scenario.Session, [], ( _, _ ) => Outcome.Ignored ) { UiText = UiText.English, Cropping = true };

        Assert.Equal( RefusalReason.Busy, edit.CanRun( context ).Reason );
    }

    [Fact]
    public void AStatusLabelThatLooksLikeTheDotKeepsItsOwnLayout( )
    {
        var ordinary = new StatusSegment( "●" );
        var dot = new StatusSegment( "Different glyph" ) { IsDot = true };

        Assert.False( ordinary.IsDot );
        Assert.True( dot.IsDot );
    }

    [Fact]
    public void InputHudKeepsDifferentInputsApartWhenTheirCaptionsMatch( )
    {
        var scenario = Scenario.Start( new AppConfig { InputHud = new( ) { Enabled = true } } );
        scenario.Send( new KeyEvent( 0, ( KeyCode ) 0xfe51, "", true, false, Modifiers.None ) { Symbol = "F12" } );
        scenario.Key( TestKeys.F12 );
        var chips = scenario.App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) && node.Payload is ChipVisual )
            .Select( node => (( ChipVisual ) node.Payload).Label );

        Assert.Equal( ["F12", "F12"], chips );
    }

    [Fact]
    public void InputHudPreservesCharacterAliasesAndUnknownInputSymbols( )
    {
        var scenario = Scenario.Start( new AppConfig { InputHud = new( ) { Enabled = true } } );
        scenario.Send( new KeyEvent( 0, ( KeyCode ) 0xe0, "", true, false, Modifiers.None ) );
        scenario.Send( new KeyEvent( 0, ( KeyCode ) 0x010000c0, "", true, false, Modifiers.None ) );
        scenario.Send( new KeyEvent( 0, KeyCode.None, "", true, false, Modifiers.None ) { Symbol = "First" } );
        scenario.Send( new KeyEvent( 0, KeyCode.None, "", true, false, Modifiers.None ) { Symbol = "Second" } );
        var chips = scenario.App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) && node.Payload is ChipVisual )
            .Select( node => (( ChipVisual ) node.Payload).Label );

        Assert.Equal( ["À ×2", "First", "Second"], chips );
    }

    [Fact]
    public void PixelEraserHintsFollowTheSliderIdentity( )
    {
        var scenario = Scenario.Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterObjectEraserMode )
            .Command( CommandNames.EraserModePixel );

        var width = scenario.App.Build( ).Single( node => node.Key.Owner == "toolbar:width" ).Bounds;
        var track = Wayscriber.Interaction.Widgets.Slider.CompactTrack( width );
        scenario.Move( track.Center.X, track.Center.Y ).Advance( 300 );
        var tooltip = scenario.App.Build( ).Single( node => node.Key.Owner == "toolbar:tooltip" );

        Assert.Equal( "Size of the pixel eraser's brush.", Assert.IsType<WidgetVisual>( tooltip.Payload ).Label );
    }
}
