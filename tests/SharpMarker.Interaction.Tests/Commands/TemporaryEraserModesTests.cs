using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TemporaryEraserModesTests
{
    [Fact]
    public void SelectingAnObjectWithRightClickCountsAsAToolChoice( )
    {
        var s = Scenario
            .Start( )
            .Press( 100, 200 )
            .Move( 200, 200 )
            .Release( );

        var ink = Assert.Single( s.Scene.Shapes );
        TemporaryEraserTests.Barrel( s.App, true );
        s.App.Handle( new PointerButton( 0, new( 150, 200 ), MouseButton.Right, true, Modifiers.None ) );
        s.App.Handle( new PointerButton( 0, new( 150, 200 ), MouseButton.Right, false, Modifiers.None ) );
        TemporaryEraserTests.Barrel( s.App, false );

        Assert.Equal( Tool.Select, TemporaryEraserTests.Current( s.App ) );
        Assert.Equal( ink.Id, Assert.Single( s.App.State.Selection ) );
    }

    [Theory]
    [InlineData( false, Tool.Rectangle )]
    [InlineData( true, Tool.Highlighter )]
    public void LeavingPassthroughResolvesItsToolAfterTemporaryErasing( bool choose, Tool expected )
    {
        var s = Scenario.Start( ).Command( CommandNames.EnterRectangleMode );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.PassthroughDrawToggle );
        if ( choose )
        {
            s.Command( CommandNames.EnterHighlighterMode );
        }

        TemporaryEraserTests.Barrel( s.App, true );
        Assert.Equal( Tool.Eraser, TemporaryEraserTests.Current( s.App ) );
        s.Command( CommandNames.TogglePassthrough );
        TemporaryEraserTests.Barrel( s.App, false );
        Assert.Equal( expected, TemporaryEraserTests.Current( s.App ) );
        Assert.False( s.App.Passthrough );
    }

    [Theory]
    [InlineData( CommandNames.ToggleLaserPointer, PresentationMode.Laser )]
    [InlineData( CommandNames.ToggleSpotlight, PresentationMode.Spotlight )]
    public void AnExplicitPresentationChoiceOutlastsEveryHolder( string command, PresentationMode expected )
    {
        var app = TemporaryEraserTests.Create( );
        app.Execute( command );
        TemporaryEraserTests.Near( app, 42, true );
        TemporaryEraserTests.Barrel( app, true );
        app.Execute( command );
        TemporaryEraserTests.Barrel( app, false );
        TemporaryEraserTests.Near( app, 42, false );

        Assert.Equal( expected, app.PresentationMode );
    }

    [Fact]
    public void AbnormalContactLossCancelsTheEraserStrokeBeforeRestoring( )
    {
        var s = Scenario.Start( ).Press( 100, 200 ).Move( 200, 200 ).Release( );
        var ink = Assert.Single( s.Scene.Shapes );
        TemporaryEraserTests.Barrel( s.App, true );
        s.Press( 150, 200 );
        TemporaryEraserTests.Barrel( s.App, false );
        Assert.Equal( Tool.Eraser, TemporaryEraserTests.Current( s.App ) );
        s.App.Handle( new PointerCanceled( 0 ) );

        Assert.False( s.App.State.HasPreview );
        Assert.Equal( Tool.Pen, TemporaryEraserTests.Current( s.App ) );
        Assert.Same( ink, Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void LostFocusCancelsAPendingHoldWithItsOriginalStroke( )
    {
        var s = Scenario.Start( ).Press( 100, 200 ).Move( 200, 200 );
        TemporaryEraserTests.Barrel( s.App, true );
        s.App.Handle( new FocusChanged( 0, true, true, false ) );

        Assert.Equal( Tool.Pen, TemporaryEraserTests.Current( s.App ) );
        Assert.False( s.App.State.HasPreview );
        Assert.Empty( s.Scene.Shapes );
        s.Press( 100, 200 ).Move( 200, 200 ).Release( );
        Assert.Single( s.Scene.Shapes );
        Assert.Equal( Tool.Pen, TemporaryEraserTests.Current( s.App ) );
    }

    [Fact]
    public void TheDefaultPrimaryButtonCannotInterruptAStroke( )
    {
        var s = Scenario.Start( ).Press( 100, 200 ).Move( 200, 200 );
        s.App.Handle( new PointerButton( 0, new( 200, 200 ), MouseButton.StylusPrimary, true, Modifiers.None ) );
        s.App.Handle( new PointerButton( 0, new( 200, 200 ), MouseButton.StylusPrimary, false, Modifiers.None ) );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.True( s.App.State.HasPreview );
        s.Release( );
        Assert.Single( s.Scene.Shapes );
    }
}
