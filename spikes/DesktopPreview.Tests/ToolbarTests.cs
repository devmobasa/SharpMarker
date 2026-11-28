using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ToolbarTests
{
    [AvaloniaFact]
    public void DrawShowsTheSharedToolbarAndPassThroughHidesItWithoutChangingInk( )
    {
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            var drawing = session.Snapshot.Document;
            var toolbar = FindToolbar( session );
            Assert.NotEmpty( toolbar.Layout.Boxes );
            session.Resize( new( 960, 640 ), 1 );
            session.Render( );
            var pixel = toolbar.Layout.Find( "tool.arrow" )!.Bounds.Center + toolbar.Shift;
            Assert.True( session.Target!.GetPixel( ( int ) pixel.X, ( int ) pixel.Y ).Alpha > 0 );
            Click( session, toolbar, "tool.arrow" );
            Assert.Equal( Tool.Arrow, session.Snapshot.Tools.CurrentTool );
            Assert.Same( drawing, session.Snapshot.Document );

            panel.PassThrough( );

            EditingTestHost.Pump( );
            Assert.True( session.Controller.Passthrough );
            Assert.False( panel.IsDrawing );
            Assert.True( panel.IsInkVisible );
            Assert.Null( FindToolbar( session ).Layout.Find( "tool.arrow" ) );
            Assert.Same( drawing, session.Snapshot.Document );

            panel.ToggleDrawing( );

            EditingTestHost.Pump( );
            Assert.False( session.Controller.Passthrough );
            Assert.True( panel.IsDrawing );
            Assert.NotEmpty( FindToolbar( session ).Layout.Boxes );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void TheEnginesPassthroughCommandSwitchesTheMacWindowBothWays( )
    {
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            Assert.True( panel.IsDrawing );
            session.Execute( CommandNames.TogglePassthrough );
            Assert.False( panel.IsDrawing );
            Assert.True( panel.IsInkVisible );
            session.Execute( CommandNames.TogglePassthrough );
            EditingTestHost.Pump( );
            Assert.True( panel.IsDrawing );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void TheToolbarOffersTheLinuxToolsAndWindowButtons( )
    {
        var session = new PreviewSession( );
        session.Resize( new( 1600, 900 ), 1 );
        var toolbar = FindToolbar( session );
        var expected = ToolbarCatalog
            .LayoutTools( session.Controller.State.Toolbar.Layout )
            .Concat( ToolbarCatalog.History )
            .Concat( ToolbarCatalog.Window )
            .Select( name => name == CommandNames.EnterPolygonMode ? "shapes" : ToolbarCatalog.IdOf( name ) );

        foreach ( var id in expected )
        {
            Assert.NotNull( toolbar.Layout.Find( id ) );
        }
    }

    internal static WidgetSurface FindToolbar( PreviewSession session )
    {
        session.Controller.Build( );
        session.Controller.SettleVisualTransitions( );

        return Assert.IsAssignableFrom<WidgetSurface>( Assert.Single( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "toolbar" ) );
    }

    internal static void Click( PreviewSession session, WidgetSurface toolbar, string id )
    {
        var box = toolbar.Layout.Find( id );
        Assert.NotNull( box );
        var point = box.Bounds.Center + toolbar.Shift;
        session.Handle( new PointerButton( session.Now, point, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, point, MouseButton.Left, false, Modifiers.None ) );
        session.Controller.Build( );
    }
}
