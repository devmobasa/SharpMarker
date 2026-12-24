using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A value typed into a widget's slider changes only by typing, and ends with Enter, Escape or a press outside.</summary>
public sealed class WidgetValueEntryTests
{
    /// <summary>The pointer moving over the slider while its value is typed leaves the value alone, as only a held press drags it.</summary>
    [Fact]
    public void MovingThePointerWhileTypingAValueChangesNothing( )
    {
        var scenario = Scenario.Start( );
        var slider = scenario
            .App.Build( )
            .First( node => node.Payload is WidgetVisual { Kind: WidgetKind.Slider } );

        var entry = Slider.Entry( slider.Bounds );
        scenario
            .Press( entry.Left + 2, entry.Top + 2 )
            .Release( );

        scenario.Move( slider.Bounds.Left + 4, slider.Bounds.Center.Y );

        Assert.True( scenario.App.Router.AcceptsText );
        Assert.False( scenario.App.State.HasPreview );
        Assert.Null( scenario.App.State.PreviewTools );
    }

    /// <summary>
    /// Enter while a slider is dragged leaves the drag going: no value entry begins and the edit stays the drag's, so the release keeps the
    /// value the drag reached.
    /// </summary>
    [Fact]
    public void EnterWhileASliderIsDraggedLeavesTheDragGoing( )
    {
        var scenario = Scenario.Start( size: new( 1920, 1080 ) );
        var node = scenario
            .App.Build( )
            .Single( n => n.Key.Owner == "toolbar:width" );

        var track = Slider.CompactTrack( node.Bounds );
        var before = scenario.Session.Tools.StyleFor( Tool.Pen ).Width;
        scenario
            .Press( track.Left + track.Width * 0.75f, track.Center.Y )
            .Key( TestKeys.Enter );

        Assert.False( scenario.App.Router.AcceptsText );

        scenario.Release( );

        Assert.NotEqual( before, scenario.Session.Tools.StyleFor( Tool.Pen ).Width );
    }

    /// <summary>
    /// An arrow key while a slider is dragged leaves the drag's edit alone: the release commits the value the drag reached, and nothing
    /// is left previewed.
    /// </summary>
    [Fact]
    public void AnArrowKeyWhileASliderIsDraggedLeavesTheDragsEdit( )
    {
        var scenario = Scenario.Start( size: new( 1920, 1080 ) );
        var node = scenario
            .App.Build( )
            .Single( n => n.Key.Owner == "toolbar:width" );

        var track = Slider.CompactTrack( node.Bounds );
        scenario.Press( track.Left + track.Width * 0.75f, track.Center.Y );
        var dragged = scenario.App.State.PreviewTools!.StyleFor( Tool.Pen ).Width;

        scenario
            .Key( TestKeys.ArrowRight )
            .Release( );

        Assert.Equal( dragged, scenario.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Null( scenario.App.State.PreviewTools );
    }

    /// <summary>
    /// Enter on a slider reached with Tab while the toolbar's grip is held begins no entry and no edit: after the release and Escape, the
    /// command palette opens, as nothing is left in the middle of a pointer interaction.
    /// </summary>
    [Fact]
    public void EnterOnASliderWhileTheGripIsHeldLeavesNoEditBehind( )
    {
        var scenario = Scenario.Start( size: new( 1920, 1080 ) );
        var toolbar = scenario
            .App.State.Surfaces.Items.OfType<ToolbarSurface>( )
            .Single( );

        var grip = scenario
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip ).Bounds.Center;

        scenario.Press( grip.X, grip.Y );
        for ( var tab = 0; tab < 64 && toolbar.Focus != "width"; tab++ )
        {
            scenario.Key( TestKeys.Tab );
        }

        Assert.Equal( "width", toolbar.Focus );

        scenario
            .Key( TestKeys.Enter )
            .Release( )
            .Key( TestKeys.Escape )
            .Command( CommandNames.OpenCommandPalette );

        Assert.Contains( scenario.App.State.Surfaces.Items, surface => surface.Id.Value == "palette" );
    }

    /// <summary>
    /// A change from outside, here a daemon action choosing the Select tool, whose next frame lays the toolbar out without the typed slider
    /// ends the entry: the toolbar no longer takes text or holds the screen, and the next press is the canvas's instead of the invisible
    /// entry's.
    /// </summary>
    [Fact]
    public void AnEntryWhoseSliderARebuildTakesAwayEnds( )
    {
        var scenario = Scenario.Start( );
        var slider = scenario
            .App.Build( )
            .First( node => node.Payload is WidgetVisual { Kind: WidgetKind.Slider } );

        var entry = Slider.Entry( slider.Bounds );
        scenario
            .Press( entry.Left + 2, entry.Top + 2 )
            .Release( )
            .Text( "12" );

        scenario.App.Execute( CommandNames.EnterSelectMode );
        scenario.App.Build( );

        Assert.False( scenario.App.Router.AcceptsText );
        Assert.DoesNotContain( scenario.App.State.Surfaces.Items, surface => surface.Traits.HasFlag( SurfaceTraits.Modal ) );

        scenario.Press( 600, 500 );

        Assert.Equal( "canvas", scenario.App.Router.PointerOwner?.Value );
    }

    /// <summary>
    /// A rebuild that loses a typed value's slider, which for the toolbar happens while a frame is built, gives the entry's edit back at the
    /// surface's next input or settle, not while it lays out; the surface takes no text from the rebuild on.
    /// </summary>
    [Fact]
    public void ALostEntryGivesItsEditBackAfterTheRebuildNotDuringIt( )
    {
        var scenario = Scenario.Start( );
        var edit = new RecordingEdit( );
        var bounds = new Rect2( 200, 300, 436, 340 );
        var surface = new EditingSurface( scenario.App.Widgets, new Slider( "font", "fontSize", 20, 8, 200 ), bounds, edit );
        scenario.App.State.Surfaces.Push( surface );
        var entry = Slider.Entry( bounds );
        scenario
            .Press( entry.Left + 2, entry.Top + 2 )
            .Release( );

        Assert.True( scenario.App.Router.AcceptsText );

        surface.Arrange( new Row( "empty", [] ), bounds );

        Assert.False( scenario.App.Router.AcceptsText );
        Assert.False( edit.Cancelled );

        scenario.Advance( 16 );

        Assert.True( edit.Cancelled );
    }

    private sealed class EditingSurface( WidgetContext app, Slider slider, Rect2 bounds, IPropertyEdit edit )
        : WidgetSurface( app, "lost-entry", slider, bounds )
    {
        protected override IPropertyEdit BeginEdit( string property ) => edit;
    }

    private sealed class RecordingEdit : IPropertyEdit
    {
        public bool Cancelled { get; private set; }

        public bool Preview( string id, PropertyValue value ) => true;

        public Outcome Commit( ) => Outcome.Consumed;

        public void Cancel( ) => Cancelled = true;
    }
}
