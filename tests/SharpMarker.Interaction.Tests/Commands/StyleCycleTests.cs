using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class StyleCycleTests
{
    [Theory]
    [InlineData( ArrowStyle.Standard, ArrowStyle.Pointy, "Arrow style: Pointy" )]
    [InlineData( ArrowStyle.Pointy, ArrowStyle.Curved, "Arrow style: Curved" )]
    [InlineData( ArrowStyle.Curved, ArrowStyle.Standard, "Arrow style: Standard" )]
    public void ArrowCycleSeedsTheNextArrowWithoutHistoryOrChangingOtherOptions( ArrowStyle before, ArrowStyle after, string notice )
    {
        var tools = ToolSettings.Create( ) with { Arrow = new( before, ArrowHeads.Both, true ) };
        var s = Scenario.Start( session: Session.Create( ) with { Tools = tools } );
        s.Command( CommandNames.CycleArrowStyle );

        Assert.Equal( tools with { Arrow = tools.Arrow with { Style = after } }, s.Session.Tools );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( 0, s.UndoCount );
        DrawArrow( s );
        var arrow = Assert.IsType<ArrowShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( after, arrow.ArrowStyle );
        Assert.Equal( ArrowHeads.Both, arrow.Heads );
    }

    [Theory]
    [InlineData( RedactionMode.Blur, RedactionMode.Pixelate, "Redaction style: Pixelate · visual only" )]
    [InlineData( RedactionMode.Pixelate, RedactionMode.Secure, "Redaction style: Secure" )]
    [InlineData( RedactionMode.Secure, RedactionMode.BlackOut, "Redaction style: Black out" )]
    [InlineData( RedactionMode.BlackOut, RedactionMode.Blur, "Redaction style: Blur · visual only" )]
    public void RedactionCycleSeedsTheNextModeWithoutHistoryOrChangingOtherOptions( RedactionMode before, RedactionMode after, string notice )
    {
        var tools = ToolSettings.Create( ) with { Redaction = new( before, RedactionAreaKind.Ellipse, 24 ) };
        var s = Scenario.Start( session: Session.Create( ) with { Tools = tools } );
        s.Command( CommandNames.CycleBlurStyle );

        Assert.Equal( tools with { Redaction = tools.Redaction with { Mode = after } }, s.Session.Tools );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( 0, s.UndoCount );
        s
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterRedactionMode )
            .Press( 250, 250 )
            .Move( 400, 350 )
            .Release( );

        var redaction = Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( after, redaction.Mode );
        Assert.Equal( RedactionAreaKind.Ellipse, redaction.Area.Kind );
        Assert.Equal( 24, redaction.Strength );
    }

    [Theory]
    [InlineData( ArrowStyle.Standard, ArrowStyle.Standard, ArrowStyle.Pointy )]
    [InlineData( ArrowStyle.Pointy, ArrowStyle.Pointy, ArrowStyle.Curved )]
    [InlineData( ArrowStyle.Curved, ArrowStyle.Curved, ArrowStyle.Standard )]
    [InlineData( ArrowStyle.Pointy, ArrowStyle.Curved, ArrowStyle.Pointy )]
    public void SelectedArrowsAgreeThenCycleAsOneUndoStep( ArrowStyle first, ArrowStyle second, ArrowStyle expected )
    {
        var s = Scenario.Start( );
        s.Command( CommandNames.EnterArrowMode );
        s.Command( ArrowStyleCommand( first ) );
        DrawArrow( s );
        s.Command( ArrowStyleCommand( second ) );
        DrawArrow( s, 400 );
        s
            .Command( CommandNames.EnterRectangleMode )
            .Press( 450, 250 )
            .Move( 550, 350 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var before = s.Scene;
        var tools = s.Session.Tools;
        var undo = s.UndoCount;
        s.Command( CommandNames.CycleArrowStyle );

        Assert.All( s.Scene.Shapes.OfType<ArrowShape>( ), arrow => Assert.Equal( expected, arrow.ArrowStyle ) );
        Assert.Equal( before.Shapes[2], s.Scene.Shapes[2] );
        Assert.Equal( tools, s.Session.Tools );
        Assert.Equal( undo + 1, s.UndoCount );
        Assert.Equal( "Arrow style: " + expected, s.App.State.Notices.Text );
        s.Command( CommandNames.Undo );
        Assert.Equal( before, s.Scene );
        s.Command( CommandNames.Redo );
        Assert.All( s.Scene.Shapes.OfType<ArrowShape>( ), arrow => Assert.Equal( expected, arrow.ArrowStyle ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void LockedSelectedArrowsRefuseWithoutChangingDefaultsOrHistory( bool grouped )
    {
        var s = Scenario.Start( );
        DrawArrow( s );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        if ( grouped )
        {
            s
                .Command( CommandNames.EnterRectangleMode )
                .Press( 450, 250 )
                .Move( 550, 350 )
                .Release( )
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects )
                .Command( CommandNames.GroupSelection );
        }

        s.Command( CommandNames.LockSelection );
        var before = s.Scene;
        var tools = s.Session.Tools;
        var undo = s.UndoCount;
        s.Command( CommandNames.CycleArrowStyle );

        Assert.Same( before, s.Scene );
        Assert.Equal( tools, s.Session.Tools );
        Assert.Equal( undo, s.UndoCount );
        Assert.Contains( "locked", s.App.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
    }

    [Fact]
    public void ALockedArrowDoesNotChooseTheStyleForEditableArrows( )
    {
        var s = Scenario.Start( );
        DrawArrow( s );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.LockSelection )
            .Command( CommandNames.EnterArrowMode )
            .Command( CommandNames.ArrowStylePointy );

        DrawArrow( s, 400 );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var locked = s.Scene.Shapes[0];
        var undo = s.UndoCount;
        s.Command( CommandNames.CycleArrowStyle );

        Assert.Equal( locked, s.Scene.Shapes[0] );
        Assert.Equal( ArrowStyle.Curved, Assert.IsType<ArrowShape>( s.Scene.Shapes[1] ).ArrowStyle );
        Assert.Equal( undo + 1, s.UndoCount );
    }

    [Fact]
    public void RedactionCycleLeavesSelectedRedactionsAloneAndArrowCycleSeedsWithNoSelectedArrows( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Press( 250, 250 )
            .Move( 400, 350 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var before = s.Scene;
        var undo = s.UndoCount;
        s.Command( CommandNames.CycleBlurStyle );
        Assert.Equal( RedactionMode.BlackOut, s.Session.Tools.Redaction.Mode );
        Assert.Same( before, s.Scene );
        s.Command( CommandNames.CycleArrowStyle );
        Assert.Equal( ArrowStyle.Pointy, s.Session.Tools.Arrow.Style );
        Assert.Same( before, s.Scene );
        Assert.Equal( undo, s.UndoCount );
    }

    [Theory]
    [InlineData( "cycle_arrow_style", "style.cycle-arrow-style", "arrow style" )]
    [InlineData( "cycle_blur_style", "style.cycle-blur-style", "blur style" )]
    public void CyclesAreInThePaletteUnboundAndJoinHelpOnceBound( string name, string id, string query )
    {
        var defaults = new CommandCatalog( new( ), UiText.English.Commands, UiText.English.Drag );
        Assert.Empty( defaults.Get( name ).Specification.DefaultBindings );
        Assert.DoesNotContain( defaults.Help( ), command => command.Name == name );
        Assert.Contains( defaults.Search( query ), command => command.Name == name );
        Assert.Contains( defaults.Search( "cycle" ), command => command.Name == name );
        var config = new AppConfig
        {
            Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( new( id ), ["Alt+J"] )
        };

        var s = Scenario.Start( config );
        Assert.Contains( s.App.Commands.Help( ), command => command.Name == name );
        s.Key( "Alt+J" );
        var tools = s.Session.Tools;
        Assert.NotEqual( ToolSettings.Create( ), tools );
        s
            .Key( "Alt+J", repeat: true )
            .Key( "Alt+J", repeat: true );

        Assert.Equal( tools, s.Session.Tools );
        s
            .Key( "Alt+J", pressed: false )
            .Key( "Alt+J" );

        Assert.NotEqual( tools, s.Session.Tools );
        Assert.Equal( 0, s.UndoCount );
    }

    [Theory]
    [InlineData( "Next arrow style", "Arrow style: Pointy" )]
    [InlineData( "Next redaction style", "Redaction style: Black out" )]
    public void ToolMenuRunsTheCycle( string label, string notice )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        s
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        ClickRow( s, "Tool" );
        ClickRow( s, label );

        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( 0, s.UndoCount );
    }

    private static void ClickRow( Scenario s, string label )
    {
        var row = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual visual && visual.Label == label );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );
    }

    private static void DrawArrow( Scenario s, float y = 250 ) => s
        .Command( CommandNames.EnterArrowMode )
        .Press( 250, y )
        .Move( 400, y + 50 )
        .Release( );

    private static string ArrowStyleCommand( ArrowStyle style ) => style switch
    {
        ArrowStyle.Pointy => CommandNames.ArrowStylePointy,
        ArrowStyle.Curved => CommandNames.ArrowStyleCurved,
        _ => CommandNames.ArrowStyleStandard
    };
}
