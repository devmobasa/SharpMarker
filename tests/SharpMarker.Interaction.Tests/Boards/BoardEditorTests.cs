using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The board editor's draft: shown on the canvas at once and kept by Done, Enter or a press outside; given up by Cancel, Escape, focus
/// leaving, another panel opening or the board changing; and written into by the colour picker and the name prompt it opens over itself.
/// </summary>
public sealed class BoardEditorTests
{
    private static readonly Rgba Slate = BoardColors.Slate;

    [Fact]
    public void TheMenusBoardPaneOpensTheEditorForTheShownBoard( )
    {
        var s = Scenario
            .Start( size: new( 1000, 700 ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Press( 300, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        MenuRow( s, "Board" );
        MenuRow( s, s.App.Commands.Get( CommandNames.EditBoard )
            .Label );

        Assert.Contains( s.App.State.Surfaces.Items, surface => surface.Id.Value == TestSurfaceNames.BoardEditor );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "board-editor:board:done" );
    }

    /// <summary>The draft shows on the canvas as it changes, while the session and every decision keep the board as it is.</summary>
    [Fact]
    public void TheDraftIsDrawnButNotKeptUntilDone( )
    {
        var s = Open( );

        Click( s, "board:color:3" );

        Assert.Equal( Slate, s.App.State.ShownBackdrop.Color );
        Assert.Equal( Slate, Assert.IsType<Backdrop>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "scene" )
                .Payload )
            .Color );

        Assert.Equal( BoardColors.Whiteboard, s.App.State.Backdrop.Color );
        Assert.Equal( BoardColors.Whiteboard, Whiteboard( s )
            .Look.Color );
    }

    [Fact]
    public void AQuestionLeavesTheBoardDraftOpenForDone( )
    {
        var s = Open( );
        Click( s, "board:color:3" );
        s.App.DirectCapture = true;

        var question = s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli );

        Assert.Null( question );

        Click( s, "board:done" );

        Assert.Equal( Slate, Whiteboard( s ).Look.Color );
    }

    [Theory]
    [InlineData( "done" )]
    [InlineData( "enter" )]
    [InlineData( "outside" )]
    public void DoneEnterOrAPressOutsideKeepsTheDraft( string how )
    {
        var s = Open( );
        Click( s, "board:color:3" );
        var shapes = s.Scene.Shapes.Length;

        _ = how switch
        {
            "done" => Click( s, "board:done" ),
            "enter" => s.Key( "Return" ),
            _ => s
                .Press( 20, 300 )
                .Release( )
        };

        Assert.Equal( Slate, Whiteboard( s )
            .Look.Color );

        Assert.Equal( s.App.State.Backdrop, s.App.State.ShownBackdrop );
        Assert.DoesNotContain( s.App.State.Surfaces.Items, surface => surface.Id.Value == TestSurfaceNames.BoardEditor );
        Assert.Equal( shapes, s.Scene.Shapes.Length );
    }

    /// <summary>A right press outside keeps the draft and goes on to open the menu where it was.</summary>
    [Fact]
    public void ARightPressOutsideKeepsTheDraftAndOpensTheMenu( )
    {
        var s = Open( );
        Click( s, "board:color:3" );

        s
            .Press( 20, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Equal( Slate, Whiteboard( s )
            .Look.Color );

        Assert.Contains( s.App.State.Surfaces.Items, surface => surface.Id.Value == TestSurfaceNames.Menu );
    }

    [Theory]
    [InlineData( "cancel" )]
    [InlineData( "escape" )]
    [InlineData( "focus" )]
    [InlineData( "panel" )]
    [InlineData( "board" )]
    public void AnyOtherWayItClosesGivesTheDraftUp( string how )
    {
        var s = Open( );
        Click( s, "board:color:3" );

        _ = how switch
        {
            "cancel" => Click( s, "board:cancel" ),
            "escape" => s.Key( TestKeys.Escape ),
            "focus" => s.Send( new FocusChanged( 1, true, true, false ) ),
            "panel" => s.Command( CommandNames.OpenCommandPalette ),
            _ => s.Command( CommandNames.ToggleBlackboard )
        };

        Assert.Equal( BoardColors.Whiteboard, Whiteboard( s )
            .Look.Color );

        Assert.Equal( s.App.State.Backdrop, s.App.State.ShownBackdrop );
        Assert.DoesNotContain( s.App.State.Surfaces.Items, surface => surface.Id.Value == TestSurfaceNames.BoardEditor );
    }

    /// <summary>The colour picker opens over the editor, its choice goes into the draft, and the editor stays open to keep it.</summary>
    [Fact]
    public void TheColourPickerWritesIntoTheDraft( )
    {
        var s = Open( );

        Click( s, "board:custom" );
        Assert.Contains( s.App.State.Surfaces.Items, surface => surface.Id.Value == TestSurfaceNames.Picker );
        s.Text( "336699" );
        Assert.Equal( new Rgba( 0x33, 0x66, 0x99 ), s.App.State.ShownBackdrop.Color );
        s.Key( "Return" );

        Assert.DoesNotContain( s.App.State.Surfaces.Items, surface => surface.Id.Value == TestSurfaceNames.Picker );
        Assert.Contains( s.App.State.Surfaces.Items, surface => surface.Id.Value == TestSurfaceNames.BoardEditor );
        Click( s, "board:done" );
        Assert.Equal( new Rgba( 0x33, 0x66, 0x99 ), Whiteboard( s )
            .Look.Color );
    }

    [Fact]
    public void PaperAndItsSpacingGoIntoTheDraft( )
    {
        var s = Open( );

        Click( s, "board:paper:Grid" );
        Assert.Equal( PaperKind.Grid, s.App.State.ShownBackdrop.Paper.Kind );
        var slider = s
            .App.Build( )
            .Single( node => node.Key.Owner == "board-editor:spacing" ).Bounds.Center;

        s
            .Move( slider.X, slider.Y )
            .Scroll( 3 );

        Assert.Equal( 46, s.App.State.ShownBackdrop.Paper.Spacing );

        Click( s, "board:done" );
        Assert.Equal( new Paper( PaperKind.Grid, 46 ), Whiteboard( s )
            .Look.Paper );
    }

    /// <summary>A board kept with the user's own pen gives the user's colour back at once; one with a colour of its own gives that.</summary>
    [Fact]
    public void ChangingTheShownBoardsPenGivesThePenItsColourAtOnce( )
    {
        var s = Open( );
        Assert.Equal( DrawingColors.Named( "black" ), Pen( s ) );

        Click( s, "board:pen:keep" );
        Click( s, "board:done" );
        Assert.Equal( DrawingColors.Named( "red" ), Pen( s ) );

        s.Command( CommandNames.EditBoard );
        Click( s, "board:pen:own" );
        Click( s, "board:pen:color" );
        s
            .Text( "2E8B57" )
            .Key( "Return" );

        Click( s, "board:done" );
        Assert.Equal( new Rgba( 0x2E, 0x8B, 0x57 ), Whiteboard( s )
            .Pen.Color );

        Assert.Equal( new Rgba( 0x2E, 0x8B, 0x57 ), Pen( s ) );
    }

    /// <summary>A change to the shown board that leaves the colour it gives the pen, such as its paper, leaves a picked colour alone.</summary>
    [Fact]
    public void ChangingPaperLeavesAPickedColourAlone( )
    {
        var s = Open( )
            .Command( CommandNames.SetColorBlue );

        s.Command( CommandNames.EditBoard );

        Click( s, "board:paper:Dots" );
        Click( s, "board:done" );

        Assert.Equal( DrawingColors.Named( "blue" ), Pen( s ) );
    }

    [Fact]
    public void ABoardCanBeSetNotToSaveItsPages( )
    {
        var s = Open( );

        Click( s, "board:persist" );
        Click( s, "board:done" );

        Assert.False( Whiteboard( s )
            .Persist );
    }

    [Fact]
    public void TheNameIsAskedForAndKept( )
    {
        var s = Open( );

        Click( s, "board:name" );
        s
            .Text( "Maths" )
            .Key( "Return" );

        Click( s, "board:done" );

        Assert.Equal( "Maths", Whiteboard( s )
            .Name );
    }

    /// <summary>The live desktop's board keeps its look: the editor offers its name and pin only.</summary>
    [Fact]
    public void TheLiveDesktopsBoardOffersOnlyItsNameAndPin( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EditBoard );

        var owners = s
            .App.Build( )
            .Select( node => node.Key.Owner )
            .ToHashSet( );

        Assert.Contains( "board-editor:board:name", owners );
        Assert.Contains( "board-editor:board:pinned", owners );
        Assert.DoesNotContain( "board-editor:board:custom", owners );
        Assert.DoesNotContain( "board-editor:board:pen:keep", owners );
    }

    /// <summary>A clear board shows the live desktop; turning it solid in the draft makes the overlay opaque while it is drawn so.</summary>
    [Fact]
    public void TheOpacityHintFollowsTheDraft( )
    {
        var s = Open( );
        Click( s, "board:transparent" );
        Assert.False( s.App.IsOpaque );

        Click( s, "board:color:3" );
        Assert.True( s.App.IsOpaque );
    }

    [Fact]
    public void ResizingKeepsTheDraft( )
    {
        var s = Open( );
        Click( s, "board:color:3" );

        s.App.ResizeViewport( new( 1024, 768 ) );

        Assert.Equal( Slate, s.App.State.ShownBackdrop.Color );
        Assert.Contains( s.App.State.Surfaces.Items, surface => surface.Id.Value == TestSurfaceNames.BoardEditor );
    }

    /// <summary>The colour picker and the name prompt close with the editor when the overlay loses focus, and nothing they send after counts.</summary>
    [Theory]
    [InlineData( "board:custom" )]
    [InlineData( "board:name" )]
    public void WhatTheEditorOpenedClosesWithIt( string opens )
    {
        var s = Open( );
        Click( s, "board:color:3" );
        Click( s, opens );

        s
            .Send( new FocusChanged( 1, true, true, false ) )
            .Text( "336699" )
            .Key( "Return" );

        Assert.DoesNotContain( s.App.State.Surfaces.Items, surface => surface.Id.Value is "board-editor" or "picker" or "board-name" );
        Assert.Equal( s.App.State.Backdrop, s.App.State.ShownBackdrop );
        Assert.Equal( BoardColors.Whiteboard, Whiteboard( s )
            .Look.Color );

        Assert.Equal( "Whiteboard", Whiteboard( s )
            .Name );
    }

    /// <summary>Giving the picker up puts the draft back as it was, clear as well as coloured.</summary>
    [Fact]
    public void GivingThePickerUpPutsTheDraftBack( )
    {
        var s = Open( );
        Click( s, "board:transparent" );

        Click( s, "board:custom" );
        s
            .Text( "336699" )
            .Key( TestKeys.Escape );

        Assert.Null( s.App.State.ShownBackdrop.Color );
        Click( s, "board:done" );

        Assert.Null( Whiteboard( s )
            .Look.Color );
    }

    /// <summary>A paste the picker started that finishes after the board changed, and the editor with it, does not reach the next picker.</summary>
    [Fact]
    public void APasteFromAPickerThatClosedReachesNoOtherPicker( )
    {
        var s = Open( );
        Click( s, "board:custom" );
        s.Key( TestKeys.CtrlV );
        var paste = Assert.Single( s.Effects.OfType<ColorClipboardRead>( ) );

        s
            .Command( CommandNames.ToggleBlackboard )
            .Command( CommandNames.EditBoard );

        Click( s, "board:custom" );
        var shown = s.App.State.ShownBackdrop.Color;
        s.Complete( paste, "#336699" );

        Assert.Equal( shown, s.App.State.ShownBackdrop.Color );
    }

    /// <summary>Keeping the picker untouched keeps the colour it opened at, here on a clear draft.</summary>
    [Fact]
    public void KeepingThePickerUntouchedKeepsTheColourItShows( )
    {
        var s = Open( );
        Click( s, "board:transparent" );

        Click( s, "board:custom" );
        s.Key( "Return" );
        Click( s, "board:done" );

        Assert.Equal( BoardColors.Whiteboard, Whiteboard( s )
            .Look.Color );
    }

    /// <summary>On an output too short for every row, the wheel scrolls the editor, and the rows below stay where the wheel left them.</summary>
    [Fact]
    public void TheEditorScrollsOnAShortOutput( )
    {
        var s = Scenario
            .Start( size: new( 1000, 360 ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EditBoard );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "board-editor:board:done" );
        var header = s
            .App.Build( )
            .Single( node => node.Key.Owner == "board-editor:header" ).Bounds;

        s
            .Move( header.Center.X, header.Bottom + 20 )
            .Scroll( -20 );

        Click( s, "board:pinned" );
        Click( s, "board:done" );

        Assert.True( Whiteboard( s )
            .Pinned );
    }

    /// <summary>
    /// Keeping a new look for the shown page keeps a redaction still waiting for a frozen desktop as Secure, as Ctrl+Shift+T does, and the
    /// capture that comes back late is not applied.
    /// </summary>
    [Fact]
    public void KeepingANewLookSettlesARedactionWaitingForTheDesktop( )
    {
        var s = Scenario
            .Start( size: new( 1000, 700 ) )
            .Command( CommandNames.NewBoard )
            .Command( CommandNames.EditBoard );

        Click( s, "board:transparent" );
        Click( s, "board:done" );
        s
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );

        s.Command( CommandNames.EditBoard );
        Click( s, "board:color:3" );
        Click( s, "board:done" );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new( new string( 'f', 64 ) ), true ), new byte[] { 1 } ) );

        Assert.Equal( RedactionMode.Secure, Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) )
            .Mode );

        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.RedactionFreeze ) );
    }

    private static Scenario Open( ) => Scenario
        .Start( size: new( 1000, 700 ) )
        .Command( CommandNames.ToggleWhiteboard )
        .Command( CommandNames.EditBoard );

    private static void MenuRow( Scenario s, string label )
    {
        var row = s
            .App.Build( )
            .Last( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: var text } && text == label ).Bounds.Center;

        s
            .Press( row.X, row.Y )
            .Release( );
    }

    private static Board Whiteboard( Scenario s ) => s.Session.Document.FindBoard( BoardId.Whiteboard )!;

    private static Rgba Pen( Scenario s ) => s.Session.Tools.StyleFor( Tool.Pen ).Stroke;

    private static Scenario Click( Scenario s, string id )
    {
        var center = s
            .App.Build( )
            .Single( node => node.Key.Owner == "board-editor:" + id ).Bounds.Center;

        return s
            .Press( center.X, center.Y )
            .Release( );
    }
}
