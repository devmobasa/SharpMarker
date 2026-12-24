using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ToolbarScaleTests
{
    [Theory]
    [InlineData( 0.5f )]
    [InlineData( 1.5f )]
    [InlineData( 2f )]
    public void PaintedToolsAndSlidersTakePointerWheelAndTypingAtTheirShownPositions( float scale )
    {
        var s = Start( scale );
        var arrow = Node( s, "toolbar:tool.arrow" );
        Assert.Same( arrow, Node( s, "toolbar:tool.arrow" ) );
        Assert.Equal( 36 * scale, arrow.Bounds.Width, 0.01f );
        Click( s, arrow.Bounds.Center );
        Assert.Equal( Tool.Arrow, s.Session.Tools.CurrentTool );

        var slider = s.App.Build( ).First( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) &&
                                                node.Payload is WidgetVisual { Kind: WidgetKind.Slider, Slider.Compact: true } );
        var before = Assert.IsType<WidgetVisual>( slider.Payload ).Value;
        s.Move( slider.Bounds.Center.X, slider.Bounds.Center.Y ).Scroll( 1 );
        var after = Assert.IsType<WidgetVisual>( Node( s, slider.Key.Owner ).Payload ).Value;
        Assert.True( after > before );

        // The value chip is the right-hand end of the compact slider.
        Click( s, new( slider.Bounds.Right - 12 * scale, slider.Bounds.Center.Y ) );
        s.Text( "18" ).Key( TestKeys.Enter );
        Assert.Equal( 18, Assert.IsType<WidgetVisual>( Node( s, slider.Key.Owner ).Payload ).Value );
    }

    [Theory]
    [InlineData( 0.5f )]
    [InlineData( 1.5f )]
    [InlineData( 2f )]
    public void OpenMenusReflowOnReloadAndKeepKeyboardAndPointerActivation( float scale )
    {
        var s = Start( 1 );
        Click( s, Node( s, "toolbar:overflow" ).Bounds.Center );
        s.App.ApplyConfiguration( new AppConfig { Toolbar = new( ) { Scale = scale, IdleFade = false } } );
        var settings = Node( s, "toolbar-popup:settings" );
        Assert.Equal( 28 * scale, settings.Bounds.Height, 0.01f );
        Click( s, settings.Bounds.Center );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:overlay-preferences" );
        s.Key( TestKeys.Tab ).Key( TestKeys.ShiftTab ).Key( TestKeys.Escape );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:settings" );
        s.Key( TestKeys.Escape );
        s.Command( CommandNames.FocusToolbar ).Key( TestKeys.Tab ).Key( TestKeys.ShiftTab ).Key( TestKeys.Tab ).Key( TestKeys.Enter );
        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
        s.Command( CommandNames.FocusToolbar ).Key( TestKeys.Tab ).Key( TestKeys.Tab ).Key( TestKeys.Space );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Theory]
    [InlineData( 0.5f, 1280 )]
    [InlineData( 1.5f, 1280 )]
    [InlineData( 2f, 1280 )]
    [InlineData( 3f, 320 )]
    public void ToolbarAndHelpFitTheOutputAndKeepTheirFreeAreasSeparate( float scale, float width )
    {
        var config = new AppConfig { Toolbar = new( ) { Scale = scale, PositionY = 1, IdleFade = false } };
        var s = Scenario.Start( config, size: new( width, 800 ) ).Command( CommandNames.ToggleHelp );
        var frame = s.App.Build( );
        var toolbar = frame.Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ).ToArray( );
        Assert.NotEmpty( toolbar );
        var help = frame.Single( node => node.Key.Owner == "help:panel" ).Bounds;
        foreach ( var node in toolbar )
        {
            Assert.InRange( node.Bounds.Left, 0, width );
            Assert.InRange( node.Bounds.Right, 0, width );
            Assert.InRange( node.Bounds.Top, 0, 800 );
            Assert.InRange( node.Bounds.Bottom, 0, 800 );
            Assert.True( node.Bounds.Intersect( help ) is not { IsEmpty: false } );
        }
    }

    [Theory]
    [InlineData( 0.5f )]
    [InlineData( 1.5f )]
    [InlineData( 2f )]
    public void ColorAndPenFeelPopoversUseTheScaledPointerAndTextCaret( float scale )
    {
        var s = Start( scale );
        Click( s, Node( s, "toolbar:pen-feel" ).Bounds.Center );
        var feel = Assert.IsType<PenFeelVisual>( Node( s, "pen-feel" ).Payload );
        var stop = PenFeelLayout.Stop( feel.Panel, 0 ).Center;
        Click( s, new( stop.X * scale, stop.Y * scale ) );
        Assert.Equal( 0, s.Session.Tools.SmoothingPasses );
        s.Key( TestKeys.Escape );

        Click( s, Node( s, "toolbar:picker" ).Bounds.Center );
        var hex = Node( s, "picker:hex" ).Bounds;
        Assert.Equal( hex, s.App.Router.TextInput?.CursorRect );
        Click( s, hex.Center );
        s.Text( "#123456" ).Key( TestKeys.Enter );
        Assert.Equal( new Rgba( 0x12, 0x34, 0x56 ), s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
    }

    private static Scenario Start( float scale ) => Scenario.Start( new AppConfig { Toolbar = new( ) { Scale = scale, IdleFade = false } },
        size: new( 3840, 2160 ) );

    private static DisplayNode Node( Scenario s, string owner ) => s.App.Build( ).Single( node => node.Key.Owner == owner );

    private static void Click( Scenario s, Point2 at ) => s.Press( at.X, at.Y ).Release( );
}
