using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RadialMenuTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ARecentColourPastTheShownPaletteRemainsReachableWithoutRepeatingShownColours( bool includeShownRecent )
    {
        var palette = Enumerable
            .Range( 0, 30 )
            .Select( index => new Rgba( ( byte ) (index * 8), 64, 64 ) )
            .ToImmutableArray( );

        var session = Session.Create( ) with { RecentColors = includeShownRecent ? [palette[29], palette[0]] : [palette[29]] };
        var s = Scenario.Start( session: session );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [new( "Thirty", palette )] );
        s
            .Command( CommandNames.EnterPenMode )
            .Move( Center.X, Center.Y )
            .Command( CommandNames.ToggleRadialMenu );

        var colors = Visual( s )!.Colors;
        Assert.Equal( 25, colors.Length );
        Assert.Equal( palette.Take( 24 ), colors.Take( 24 ).Select( swatch => swatch.Color ) );
        Assert.DoesNotContain( colors.Take( 24 ), swatch => swatch.Recent );
        Assert.Equal( palette[29], Assert.Single( colors.Where( swatch => swatch.Recent ) ).Color );

        Click( s, At( 360f * 24 / 25, ColorRing ) );

        Assert.Equal( palette[29], s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void TheCurrentColourIsMarkedAndRecentColoursFollowThePalette( )
    {
        var s = Open( );
        var visual = Visual( s )!;

        Assert.True( visual.Colors.Single( swatch => swatch.Active )
                         .Color ==
                     s.Session.Tools.StyleFor( Tool.Pen )
                         .Stroke );

        Assert.DoesNotContain( visual.Colors, swatch => swatch.Recent );
        var recent = new Rgba( 10, 200, 210 );
        var session = Session.Create( ) with { RecentColors = [recent, visual.Colors[0].Color] };
        var colors = Visual( Scenario
            .Start( session: session )
            .Move( 400, 300 )
            .Command( CommandNames.ToggleRadialMenu ) )!.Colors;

        Assert.Equal( (recent, true), (colors[^1].Color, colors[^1].Recent) );
        Assert.Equal( visual.Colors.Length + 1, colors.Length );
    }

    [Fact]
    public void TheGaugeDragsTheSizeAsOneChangeWithTheMenuOpen( )
    {
        var s = Open( );
        var top = At( 0, SizeRing );
        var right = At( 90, SizeRing );

        s.Press( top.X, top.Y );
        Assert.True( Visual( s )!.Size!.Dragging );
        Assert.Equal( 0.5f, Visual( s )!.Size!.Fraction, 2 );
        Assert.Equal( 6, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        s
            .Move( right.X, right.Y )
            .Move( 800, 300 )
            .Release( );

        var width = s.Session.Tools.StyleFor( Tool.Pen ).Width;

        Assert.True( width > 20, $"Width {width}" );
        Assert.True( Visual( s )!.Size!.Fraction > 0.8f );
        Assert.False( Visual( s )!.Size!.Dragging );
        Assert.Equal( "radial-menu", s.Surfaces.Last( ) );
    }

    [Theory]
    [InlineData( TestKeys.ShiftF1 )]
    [InlineData( TestKeys.CtrlAltJ )]
    public void RefusedShortcutsKeepTheGaugePreviewAndCaptureUntilRelease( string chord )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "boards.duplicate-board" ), ["Ctrl+Alt+J"] ) };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleWhiteboard )
            .Move( Center.X, Center.Y )
            .Command( CommandNames.ToggleRadialMenu );

        var top = At( 0, SizeRing );
        var right = At( 90, SizeRing );
        s
            .Press( top.X, top.Y )
            .Move( right.X, right.Y );

        var capture = s.App.Router.Captured;
        var preview = Visual( s )!.Size!;
        Assert.True( preview.Dragging );
        Assert.NotNull( capture );
        s.Key( chord );
        Assert.Contains( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.Equal( preview, Visual( s )!.Size );
        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        s
            .Move( 800, 300 )
            .Release( );

        Assert.True( s.Session.Tools.StyleFor( Tool.Pen )
                         .Width >
                     20 );

        Assert.False( Visual( s )!.Size!.Dragging );
        s.Key( chord );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.True( s.Surfaces.Contains( TestSurfaceNames.Help ) || s.Session.Document.ActiveBoard.Name == "Whiteboard (copy)" );
    }

    [Fact]
    public void TheGaugeSetsTextSizeForTheTextToolAndStrengthForRedaction( )
    {
        var text = Open( "enter_text_mode" );
        var top = At( 0, SizeRing );
        text
            .Press( top.X, top.Y )
            .Release( );

        Assert.Equal( 48, text.Session.Tools.Text.Size );
        Assert.Equal( "48 px", Visual( text )!.Size!.Value );
        var redaction = Open( "enter_redaction_mode" );
        redaction
            .Press( top.X, top.Y )
            .Release( );

        Assert.Equal( 26, redaction.Session.Tools.Redaction.Strength );
    }

    [Fact]
    public void TheWheelAnywhereStepsTheSizeAndKeepsTheMenu( )
    {
        var s = Open( );
        var before = s.Session.Tools.StyleFor( Tool.Pen ).Width;

        s
            .Move( 790, 590 )
            .Scroll( 1 )
            .Scroll( 1 );

        Assert.Equal( before + 2, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        Assert.Equal( "radial-menu", s.Surfaces.Last( ) );
    }

    [Theory]
    [InlineData( false, "6 px", "7 px" )]
    [InlineData( true, "48 px", "56 px" )]
    public void TheRadialSizeGaugeFollowsTheToolbarTarget( bool highlight, string initial, string adjusted )
    {
        var s = Scenario.Start( );
        if ( highlight )
        {
            s.Command( CommandNames.ToggleHighlightPointer );
        }

        s.Press( Center.X, Center.Y, button: MouseButton.Middle ).Release( button: MouseButton.Middle );
        Assert.Equal( initial, Visual( s )?.Size?.Value );
        s.Scroll( 1 );

        Assert.Equal( adjusted, Visual( s )?.Size?.Value );
        Assert.Equal( highlight ? 6 : 7, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( highlight ? 56 : 48, s.App.State.Config.ClickHighlight.Radius );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void WithoutASizeTheGaugeHidesAndAPressThereCloses( )
    {
        var s = Open( "enter_select_mode" );
        Assert.Null( Visual( s )!.Size );

        var top = At( 0, SizeRing );
        s
            .Press( top.X, top.Y )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void EscapeTheCentreAndAPressOutsideCloseItWithoutDrawing( )
    {
        var escape = Open( )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, escape.Surfaces );
        Assert.Null( escape.App.State.Notices.Text );

        var center = Click( Open( ), Center );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, center.Surfaces );

        var outside = Open( )
            .Press( 700, 450 )
            .Move( 650, 480 )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, outside.Surfaces );
        Assert.Empty( outside.Scene.Shapes );
    }

    [Fact]
    public void ARightPressClosesItAndOpensTheCanvasMenuThere( )
    {
        var s = Open( )
            .Press( 700, 500, button: MouseButton.Right );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Equal( "menu", s.Surfaces.Last( ) );
    }

    [Fact]
    public void ARightPressDuringAGaugeDragCancelsTheSizeAndClosesIt( )
    {
        var s = Open( );
        var top = At( 0, SizeRing );
        var right = At( 90, SizeRing );
        s
            .Press( top.X, top.Y )
            .Move( right.X, right.Y )
            .Press( right.X, right.Y, button: MouseButton.Right );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        s
            .Release( button: MouseButton.Right )
            .Release( );

        Assert.Equal( 6, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void AMiddlePressWhileOpenClosesIt( )
    {
        var s = Open( )
            .Press( 100, 100, button: MouseButton.Middle )
            .Release( button: MouseButton.Middle );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void AnotherKeyClosesItAndRunsAsAShortcut( )
    {
        var s = Open( )
            .Key( "T" );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ItsKeyClosesIt( )
    {
        var config = new SharpMarker.Config.AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "tool.radial-menu" ), ["Ctrl+Alt+M"] ) };
        var s = Scenario
            .Start( config )
            .Move( 400, 300 )
            .Key( "Ctrl+Alt+M" );

        Assert.Equal( "radial-menu", s.Surfaces.Last( ) );

        s.Key( "Ctrl+Alt+M" );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void ItsKeyWaitsForAToolbarDragWhileAPaletteRowStillOpensIt( )
    {
        var config = new SharpMarker.Config.AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "tool.radial-menu" ), ["Ctrl+Alt+M"] ) };
        var s = Scenario.Start( config );
        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip ).Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( grip.X + 40, grip.Y + 40 )
            .Key( "Ctrl+Alt+M" );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        s
            .Release( )
            .Key( "Ctrl+Alt+M" );

        Assert.Equal( "radial-menu", s.Surfaces.Last( ) );

        // A palette row runs on its release, so the menu opens from it.
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "radial menu" );

        var row = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command } );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.Equal( "radial-menu", s.Surfaces.Last( ) );
    }

    [Fact]
    public void OpeningItClosesOtherPopupsAndOpeningThemClosesIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleHelp )
            .Move( 400, 300 )
            .Command( CommandNames.ToggleRadialMenu );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );

        s.Command( CommandNames.OpenCommandPalette );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void LosingFocusClosesIt( )
    {
        var s = Open( )
            .Send( new FocusChanged( 0, true, true, false ) );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void WhileZoomedTheMiddleButtonStillPans( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ZoomIn );

        var pan = s.App.State.Viewport.Pan;

        s
            .Press( 400, 300, button: MouseButton.Middle )
            .Move( 450, 340 )
            .Release( button: MouseButton.Middle );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.NotEqual( pan, s.App.State.Viewport.Pan );
    }

    [Fact]
    public void AMiddlePressDuringAStrokeOrWhileTypingOpensNothing( )
    {
        var stroke = Scenario
            .Start( )
            .Press( 100, 100 )
            .Move( 150, 150 )
            .Press( 150, 150, button: MouseButton.Middle );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, stroke.Surfaces );

        var typing = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hi" )
            .Press( 500, 400, button: MouseButton.Middle );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, typing.Surfaces );
    }

    [Fact]
    public void TheLayoutReadsWedgesColoursAndTheGaugeByAngle( )
    {
        Assert.Equal( 0, RadialMenuLayout.ToolAt( 22 * MathF.PI / 180 ) );
        Assert.Equal( 1, RadialMenuLayout.ToolAt( 23 * MathF.PI / 180 ) );
        Assert.Equal( 0, RadialMenuLayout.ToolAt( 338 * MathF.PI / 180 ) );
        Assert.Equal( 0.5f, RadialMenuLayout.SizeFraction( 0 ), 3 );
        Assert.Equal( 1, RadialMenuLayout.SizeFraction( 150 * MathF.PI / 180 ) );
        Assert.Equal( 0, RadialMenuLayout.SizeFraction( 210 * MathF.PI / 180 ) );
        Assert.Equal( new RadialHit( RadialPart.Center ), RadialMenuLayout.HitTest( Center, new( 410, 300 ), null, 6, UiText.English.Radial.Slices ) );
        Assert.Equal( new RadialHit( RadialPart.None ), RadialMenuLayout.HitTest( Center, new( 435, 300 ), null, 6, UiText.English.Radial.Slices ) );
        Assert.Equal( new RadialHit( RadialPart.None ), RadialMenuLayout.HitTest( Center, At( 54, ChildRing ), null, 6, UiText.English.Radial.Slices ) );
        Assert.Equal( new RadialHit( RadialPart.Child, 1 ), RadialMenuLayout.HitTest( Center, At( 54, ChildRing ), 2, 6, UiText.English.Radial.Slices ) );
        Assert.Equal( new RadialHit( RadialPart.Color, 3 ), RadialMenuLayout.HitTest( Center, At( 180, ColorRing ), null, 6, UiText.English.Radial.Slices ) );
        Assert.Equal( new RadialHit( RadialPart.Size ), RadialMenuLayout.HitTest( Center, At( 300, SizeRing ), null, 6, UiText.English.Radial.Slices ) );
        Assert.Equal( new RadialHit( RadialPart.None ), RadialMenuLayout.HitTest( Center, At( 180, SizeRing ), null, 6, UiText.English.Radial.Slices ) );
    }
}
