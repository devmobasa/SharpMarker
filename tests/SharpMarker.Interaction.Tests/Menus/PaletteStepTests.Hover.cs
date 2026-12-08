using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PaletteStepTests
{
    [Fact]
    public void HoverRepaintReusesTheFooterWhenTheHintsStayTheSame( )
    {
        var s = Step( PaletteCommandNames.Theme );
        var dark = RowNode( s, "Dark" ).Bounds.Center;
        var light = RowNode( s, "Light" ).Bounds.Center;
        s.Move( dark.X, dark.Y );
        var warmedFooter = PaintedPaletteFooter( s );

        s.Move( light.X, light.Y );
        var repaintedFooter = PaintedPaletteFooter( s );

        Assert.Equal( "Light", Focused( s ).Label );
        Assert.Same( warmedFooter, repaintedFooter );
    }

    private static string PaintedPaletteFooter( Scenario s )
    {
        // The full display list can reuse an equal node even if the palette creates a new label.
        var surface = s.App.State.Surfaces.Items.Single( item => item.Id.Value == TestSurfaceNames.Palette );
        var builder = new DisplayListBuilder( );
        surface.Build( builder, new( s.App.State.Viewport.Size ) );

        var frame = builder.Build( );
        var footer = frame.Single( node => node.Key.Owner == "palette:hint" );

        return (( WidgetVisual ) footer.Payload).Label;
    }

    [Theory]
    [InlineData( PaletteCommandNames.Board )]
    [InlineData( PaletteCommandNames.Page )]
    [InlineData( PaletteCommandNames.Template )]
    public void ClickingTheThumbnailKeepsThePaletteOpenWithoutExecutingARow( string command )
    {
        var s = Ready( )
            .Command( CommandNames.NewBoard, BoardTemplates.Blackboard with { Name = "Other lecture" } )
            .Command( command )
            .Key( TestKeys.End );

        var session = s.Session;
        var target = s.App
            .Build( )
            .Single( node => node.Key.Owner == "palette:thumbnail" ).Bounds.Center;
        s
            .Press( target.X, target.Y )
            .Release( );
        Assert.Same( session, s.Session );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
    }

    [Theory]
    [InlineData( PaletteCommandNames.Board )]
    [InlineData( PaletteCommandNames.Page )]
    [InlineData( PaletteCommandNames.Template )]
    public void NavigationThumbnailsAlsoWaitForTheHoverDeadline( string command )
    {
        var s = Ready( )
            .Command( CommandNames.NewBoard, BoardTemplates.Blackboard with { Name = "Other lecture" } )
            .Command( command );
        var session = s.Session;
        var before = Thumbnail( s );
        var target = AlternateThumbnailRow( s ).Bounds.Center;
        s
            .Move( target.X, target.Y )
            .Advance( 149 );
        Assert.Equal( before, Thumbnail( s ) );
        s
            .Move( 10, 590 )
            .Advance( 1 );
        Assert.Equal( before, Thumbnail( s ) );
        s
            .Move( target.X, target.Y )
            .Advance( 150 );
        Assert.NotEqual( before, Thumbnail( s ) );
        Assert.Same( session, s.Session );
        s.Key( TestKeys.Escape );
        Assert.Same( session, s.Session );
    }

    [Theory]
    [InlineData( PaletteCommandNames.Theme, "Light" )]
    [InlineData( PaletteCommandNames.Colour, "Colour: Red · #FF0000" )]
    [InlineData( PaletteCommandNames.Preset, "Lecture ink" )]
    [InlineData( PaletteCommandNames.Font, "Lecture Sans" )]
    [InlineData( PaletteCommandNames.Profile, "Print" )]
    [InlineData( PaletteCommandNames.Layout, "Advanced" )]
    [InlineData( PaletteCommandNames.StatusPosition, "Top right" )]
    [InlineData( PaletteCommandNames.ZoomPosition, "Top right" )]
    [InlineData( PaletteCommandNames.HudPosition, "Top right" )]
    public void HoverPreviewsEachValueKindOnlyAfterItsDeadlineAndEscapeRestoresIt( string command, string label )
    {
        var s = Step( command );
        var before = EffectiveValue( s, command );
        var session = s.Session;
        var config = s.App.State.Config;
        var target = RowNode( s, label ).Bounds.Center;
        s
            .Move( target.X, target.Y )
            .Advance( 149 );
        Assert.Equal( before, EffectiveValue( s, command ) );
        s.Advance( 1 );
        Assert.NotEqual( before, EffectiveValue( s, command ) );
        Assert.Same( session, s.Session );
        Assert.Same( config, s.App.State.Config );
        Assert.All( s.Effects, effect => Assert.IsType<SetCursor>( effect ) );
        s.Key( TestKeys.Escape );
        Assert.Equal( before, EffectiveValue( s, command ) );
        Assert.Same( session, s.Session );
        Assert.Same( config, s.App.State.Config );
        Assert.All( s.Effects, effect => Assert.IsType<SetCursor>( effect ) );
    }

    [Theory]
    [InlineData( TestKeys.Escape )]
    [InlineData( TestKeys.CtrlK )]
    [InlineData( "outside" )]
    [InlineData( "focus-lost" )]
    public void EveryCloseRemovesTheSelectedDrawingPreviewWithoutChangingHistory( string close )
    {
        var s = Selected( );
        var session = s.Session;
        var depth = s.UndoCount;
        s
            .Command( PaletteCommandNames.Colour )
            .Key( TestKeys.End );

        Assert.NotNull( s.App.State.Preview );
        Close( s, close );
        Assert.Null( s.App.State.Preview );
        Assert.Same( session, s.Session );
        Assert.Equal( depth, s.UndoCount );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration or SaveOverlayPreferences or SaveToolbar );
    }

    private static object EffectiveValue( Scenario s, string command ) => command switch
    {
        PaletteCommandNames.Theme => s.App.LightChrome,
        PaletteCommandNames.Colour or PaletteCommandNames.Preset => (s.App.State.PreviewTools ?? s.Session.Tools).StyleFor( Tool.Pen ).Stroke,
        PaletteCommandNames.Font => (s.App.State.PreviewTools ?? s.Session.Tools).Text.Family,
        PaletteCommandNames.Profile => s.App.Colors,
        PaletteCommandNames.Layout => s.App.State.Toolbar.Layout,
        PaletteCommandNames.ZoomPosition => s.App.State.StatusBarOptions.ZoomPillPosition,
        PaletteCommandNames.StatusPosition => s.App.State.StatusBarOptions.StatusBarPosition,
        _ => s.App.State.InputHudOptions.Position
    };

    private static SceneThumbnailVisual Thumbnail( Scenario s ) =>
        ( SceneThumbnailVisual ) s.App.Build( ).Single( node => node.Key.Owner == "palette:thumbnail" ).Payload;

    private static DisplayNode AlternateThumbnailRow( Scenario s ) => s.App
        .Build( )
        .First( node => node.Key.Owner == TestNodeNames.PaletteRow &&
            node.Payload is WidgetVisual { Kind: WidgetKinds.Command, Focused: false, Checked: not true } );
}
