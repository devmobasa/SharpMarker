using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Notices;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ResultButtonTests
{
    [Fact]
    public void RetainedClearUndoLeavesANewerPolygonDraftIntact( )
    {
        var s = Draw( Scenario.StartCanvas( ) ).Command( CommandNames.ClearCanvas );
        var undo = Action( s, "Undo" );
        s.Command( CommandNames.EnterFreeformPolygonMode ).Press( 500, 300 ).Release( );
        var canvas = Assert.Single( s.App.State.Surfaces.Items.OfType<CanvasSurface>( ) );
        Assert.True( canvas.HasFreeformDraft );

        undo.Run( );

        Assert.True( canvas.HasFreeformDraft );
        Assert.Empty( s.Scene.Shapes );
        Assert.False( s.App.NoticeToastShown );
        s.Advance( 500 ).Press( 600, 300 ).Release( );
        s.Advance( 500 ).Press( 600, 400 ).Release( ).Key( "Enter" );
        Assert.Equal( 3, Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) ).Vertices.Length );
    }

    [Fact]
    public void ClearOffersUndoForExactlyItsHistoryStepAndKeepsItInActivity( )
    {
        var s = Draw( Scenario.StartCanvas( ) );
        var original = s.Scene;
        s.Command( CommandNames.ClearCanvas );
        Assert.Equal( "Cleared 1 drawing · Ctrl+Z to undo", Message( s ) );
        var undo = Action( s, "Undo" );
        Click( s, "Undo" );
        Assert.Same( original, s.Scene );

        s.Command( CommandNames.Redo );
        Draw( s );
        var later = s.Scene;
        undo.Run( );
        Assert.Same( later, s.Scene );
    }

    [Fact]
    public void ClearNamesTheConfiguredUndoKey( )
    {
        var config = new AppConfig { Keybindings = new AppConfig( ).Keybindings.Add( new( CommandIds.EditUndo ), ["Alt+U"] ) };
        var s = Draw( Scenario.StartCanvas( config ) ).Command( CommandNames.ClearCanvas );
        Assert.Equal( "Cleared 1 drawing · Alt+U to undo", Message( s ) );
    }

    [Fact]
    public void ShapeAdmissionOffersTheExactSetting( )
    {
        var s = Draw( Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } ) );
        s.Press( 600, 300 ).Move( 640, 340 ).Release( );
        Assert.Contains( "Shape limit", Message( s ), StringComparison.Ordinal );
        Click( s, "Settings" );
        var launch = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "session", launch.Section );
        Assert.Equal( "session.maxShapesPerPage", launch.Field?.ToString( ) );
    }

    [Fact]
    public void DisabledContextMenuOffersItsExactSetting( )
    {
        var s = Scenario.StartCanvas( new AppConfig { Overlay = new( ) { ContextMenu = false } } );
        s.Command( CommandNames.OpenSelectionProperties );
        Assert.Equal( "The context menu is off in Settings", Message( s ) );
        Click( s, "Settings" );
        Assert.Equal( "overlay.contextMenu", Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) ).Field?.ToString( ) );
    }

    internal static Scenario Draw( Scenario s ) => s.Press( 300, 250 ).Move( 350, 280 ).Release( );

    internal static string Message( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner.EndsWith( ":label", StringComparison.Ordinal ) )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Single( ).Label;

    internal static NoticeAction Action( Scenario s, string label )
    {
        var history = s.App.State.Operations.History;
        var entry = history[0];
        var action = new[] { entry.First, entry.Second }.Single( item => item?.Label == label );
        Assert.NotNull( action );

        return action;
    }

    internal static void Click( Scenario s, string label )
    {
        var point = s.App.Build( )
            .Single( node => node.Payload is WidgetVisual { Kind: WidgetKinds.ActionButton } visual && visual.Label == label ).Bounds.Center;
        s.Press( point.X, point.Y ).Release( );
    }
}
