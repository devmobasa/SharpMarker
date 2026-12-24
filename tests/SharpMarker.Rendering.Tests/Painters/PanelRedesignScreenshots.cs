using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Properties and the canvas menu, opened through the real runtime and painted by the production composer. Every case checks that
/// the panel and its rows stay on the output; with WAYSCRIBER_SCREENSHOT_OUTPUT set it also writes the cropped evidence images.
/// </summary>
public sealed class PanelRedesignScreenshots
{
    private static readonly Rgba Board = new( 248, 249, 252 );

    public static TheoryData<string, float> Cases
    {
        get
        {
            var cases = new TheoryData<string, float>( );
            foreach ( var subject in new[]
                     {
                         "text", "note", "arrow", "polygon", "image", "redaction", "mixed", "locked", "eraser", "tooltip", "keyboard", "menu", "menu-tool",
                         "menu-share"
                     } )
            {
                cases.Add( subject, 1 );
                cases.Add( subject, 2 );
            }

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void PanelsAndTheirRowsStayOnTheOutput( string subject, float scale ) => Shoot( subject, scale, new( 960, 720 ), crop: true );

    [Theory]
    [InlineData( "text", 2f )]
    [InlineData( "text", 5f / 3f )]
    [InlineData( "mixed", 2f )]
    [InlineData( "menu", 2f )]
    [InlineData( "menu", 5f / 3f )]
    public void PanelsFitAFourHundredPixelOutput( string subject, float scale ) => Shoot( subject, scale, new( 400, 600 ), crop: false );

    private static void Shoot( string subject, float scale, Size2 size, bool crop )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var image = ScenePngBuilder.Image( 160, 100, PngColor.Rgba, ( x, y ) => new( ( byte ) (40 + x), ( byte ) (90 + y), ( byte ) (200 - x / 2) ) );
        using var composer = new FrameComposer( text, _ => image );
        var time = new ManualTimeProvider( );
        var app = new InteractionController( new AppConfig( ), time, text, size, Scene( subject, size ) );
        var owner = Open( app, subject, size );
        if ( subject == "keyboard" )
        {
            // Tab moves through the controls in reading order and skips section headers: color, six chips, width, opacity, then the
            // arrow style segments.
            for ( var index = 0; index < 11; index++ )
            {
                app.Handle( new KeyEvent( 0, KeyCode.Tab, "", true, false, Modifiers.None ) );
            }

            Assert.Contains( app.Build( ), node => node.Key.Owner == "properties:arrowStyle:Pointy" && node.Payload is WidgetVisual { Focused: true } );
        }

        if ( subject == "tooltip" )
        {
            // Keyboard focus on an icon button shows its tooltip beside the button, not under the panel.
            var rotate = app
                .Build( )
                .Single( node => node.Key.Owner == "properties:rotate_selection_clockwise" ).Bounds.Center;

            app.Handle( new PointerMoved( 0, rotate, PointerButtons.None, Modifiers.None ) );
            time.Advance( TimeSpan.FromMilliseconds( 300 ) );
            app.Handle( new Tick( time.GetTimestamp( ) ) );
            Assert.Contains( app.Build( ), node => node.Key.Owner == "properties:tooltip" );
        }

        var nodes = app.Build( );

        // The menu's open submenu is a panel of its own beside it; each row stays inside one of the two.
        var panels = nodes
            .Where( node => node.Key.Owner == owner + ":panel" || node.Key.Owner == owner + ":submenu" )
            .Select( node => node.Bounds )
            .ToArray( );

        Assert.Equal( subject is "menu-tool" or "menu-share" ? 2 : 1, panels.Length );
        var panel = panels.Aggregate( ( union, next ) => union.Union( next ) );
        Assert.True( panel is { Left: >= 0, Top: >= 0 } && panel.Right <= size.Width && panel.Bottom <= size.Height, subject + " panel leaves the output" );
        foreach ( var node in nodes.Where( node =>
                     node.Key.Owner.StartsWith( owner + ":", StringComparison.Ordinal ) &&
                     node.Payload is WidgetVisual &&
                     !node.Key.Owner.EndsWith( ":tooltip", StringComparison.Ordinal ) ) )
        {
            Assert.True(
                panels.Any( bounds =>
                    node.Bounds.Left >= bounds.Left - 0.01f &&
                    node.Bounds.Right <= bounds.Right + 0.01f &&
                    node.Bounds.Top >= bounds.Top - 0.01f &&
                    node.Bounds.Bottom <= bounds.Bottom + 0.01f ), $"{node.Key} leaves its panel" );
        }

        // Every colour field shows its whole value (#RRGGBB, or #RRGGBBAA with alpha) beside the swatch, whatever sits on its row.
        foreach ( var node in nodes.Where( node => node.Payload is WidgetVisual { Kind: WidgetKind.ColorField } ) )
        {
            var detail = (( WidgetVisual ) node.Payload).Detail!;
            var room = node.Bounds.Width - SharpMarker.Interaction.Widgets.PanelGrid.ColorText - SharpMarker.Interaction.Widgets.PanelGrid.TextInset;
            Assert.True( text.Layout( detail, new( "Sans", 12 ), null )
                             .Size.Width <=
                         room, $"{node.Key}: {detail} is cut short" );
        }

        using var target = new SKBitmap( ( int ) MathF.Round( size.Width * scale ), ( int ) MathF.Round( size.Height * scale ), SKColorType.Bgra8888,
            SKAlphaType.Premul );

        composer.Render( target, nodes, app.State.Viewport, scale );
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { } folder )
        {
            return;
        }

        var focus = crop ? Focus( app, panel, size ) : new Rect2( 0, 0, size.Width, size.Height );
        var area = SKRectI.Round( new SKRect( focus.Left * scale, focus.Top * scale, focus.Right * scale, focus.Bottom * scale ) );
        using var cropped = new SKBitmap( area.Width, area.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        Assert.True( target.ExtractSubset( cropped, area ) );
        Directory.CreateDirectory( folder );
        using var encoded = SKImage
            .FromBitmap( cropped )
            .Encode( SKEncodedImageFormat.Png, 100 );

        var name = subject + (size.Width == 400 ? "-400" : "") + "-" + (scale == 2 ? "2x" : scale == 1 ? "1x" : "1.67x") + ".png";
        File.WriteAllBytes( Path.Combine( folder, name ), encoded.ToArray( ) );
    }

    private static Rect2 Focus( InteractionController app, Rect2 panel, Size2 size )
    {
        var selection = app.State.Kinds.SelectionBounds( app.State.Scene.Shapes.Where( shape => app.State.Selection.Contains( shape.Id ) ),
            app.State.ShapeContext );

        var focus = selection is { } bounds
            ? panel.Union( Rect2.FromPoints( app.State.Viewport.ToScreen( new Point2( bounds.Left, bounds.Top ) ),
                app.State.Viewport.ToScreen( new Point2( bounds.Right, bounds.Bottom ) ) ) )
            : panel;

        return new( MathF.Max( 0, focus.Left - 16 ), MathF.Max( 0, focus.Top - 16 ), MathF.Min( size.Width, focus.Right + 16 ),
            MathF.Min( size.Height, focus.Bottom + 16 ) );
    }

    private static string Open( InteractionController app, string subject, Size2 size )
    {
        app.Execute( CommandNames.EnterSelectMode );
        if ( subject.StartsWith( "menu", StringComparison.Ordinal ) )
        {
            // Below the toolbar, which wraps on a narrow output and answers right-click with its own menu.
            var toolbarBottom = app
                .Build( )
                .Where( node => node.Key.Owner.StartsWith( TestNodeNames.Toolbar, StringComparison.Ordinal ) )
                .Max( node => node.Bounds.Bottom );

            var point = new Point2( size.Width < 500 ? 40 : 300, MathF.Max( size.Width < 500 ? 110 : 140, toolbarBottom + 16 ) );
            app.Handle( new PointerButton( 0, point, MouseButton.Right, true, Modifiers.None ) );
            app.Handle( new PointerButton( 0, point, MouseButton.Right, false, Modifiers.None ) );
            var downs = subject == "menu-share" ? 8 : 0;
            for ( var index = 0; index < downs; index++ )
            {
                app.Handle( new KeyEvent( 0, KeyCode.ArrowDown, "", true, false, Modifiers.None ) );
            }

            if ( subject != "menu" )
            {
                app.Handle( new KeyEvent( 0, KeyCode.Enter, "", true, false, Modifiers.None ) );
            }

            return "menu";
        }

        if ( subject == "eraser" )
        {
            // With nothing selected, Properties show only the eraser's own settings.
            app.Execute( CommandNames.SelectAllObjects );
            app.Execute( CommandNames.OpenSelectionProperties );
            app.Execute( CommandNames.EraserModePixel );

            return "properties";
        }

        app.Execute( subject == "redaction" ? "select_previous_object" : "select_all_objects" );
        if ( subject == "locked" )
        {
            app.Execute( CommandNames.LockSelection );
        }

        app.Execute( CommandNames.OpenSelectionProperties );

        return "properties";
    }

    private static Session Scene( string subject, Size2 size )
    {
        var session = Session.Create( );
        var tools = session.Tools;
        var x = size.Width < 500 ? 40f : 120f;
        var ink = tools.StyleFor( Tool.Pen ) with { Stroke = new Rgba( 200, 20, 80 ), Width = 6 };
        var assets = ImmutableDictionary<AssetId, AssetInfo>.Empty;
        ImmutableArray<Shape> shapes = subject switch
        {
            "text" => [Text( tools, x, "Quarterly review\nShip the release on Friday", null )],
            "note" => [Text( tools, x, "Call the venue about the projector", StickyNotes.Colors[0].Color )],
            "arrow" or "keyboard" =>
            [
                new ArrowShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( x, 260 ), 0 ),
                    Style = ink,
                    End = new( 220, -60 ),
                    ArrowStyle = ArrowStyle.Curved,
                    Bend = 0.3f,
                    Label = 2
                }
            ],
            "polygon" =>
            [
                new PolygonShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( x, 180 ), 0 ),
                    Style = ink with { Stroke = new Rgba( 30, 120, 160 ), Fill = new Rgba( 150, 210, 230 ) },
                    Vertices = PolygonGeneratorGeometry.Regular( new( 0, 0, 160, 160 ), 6 ),
                    Generator = new( PolygonGeneratorKind.Regular, 6 )
                }
            ],
            "image" => [Image( tools, x, out assets )],
            "redaction" => [Text( tools, x, "Card 4242 4242 4242 4242\nAccount: dana@example.com", null ), Redaction( x )],
            "menu" or "menu-tool" or "menu-share" => [Text( tools, x + 400, "Agenda", null )],
            "locked" or "eraser" or "tooltip" =>
            [
                new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( x, 170 ), 0 ),
                    Style = ink with { Stroke = new Rgba( 64, 156, 255 ), Fill = new Rgba( 196, 226, 255 ) },
                    Size = new( 160, 100 )
                }
            ],
            _ =>
            [
                new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( x, 170 ), 0 ),
                    Style = ink with { Stroke = new Rgba( 64, 156, 255 ) },
                    Size = new( 140, 90 )
                },
                new ArrowShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( x + 20, 330 ), 0 ),
                    Style = ink,
                    End = new( 160, -40 )
                },
                Text( tools, x, "Draft", null ) with { Placement = new( new( x, 400 ), 0 ) }
            ]
        };

        var scene = session.Document.Scenes[0] with { Shapes = shapes };
        var pictured = session with { Document = session.Document with { Assets = assets } };

        return pictured.WithPageOnSolidBoard( scene, Board );
    }

    private static TextShape Text( ToolSettings tools, float x, string value, Rgba? background ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, 200 ), 0 ),
        Style = tools.StyleFor( Tool.Text ) with { Stroke = background is null ? new Rgba( 67, 217, 81 ) : StickyNotes.Ink, Opacity = 1 },
        Text = value,
        TextStyle = tools.Text with { Size = 24, Background = background },
        WrapWidth = background is null ? null : StickyNotes.DefaultWrapWidth
    };

    private static ImageShape Image( ToolSettings tools, float x, out ImmutableDictionary<AssetId, AssetInfo> assets )
    {
        var asset = new AssetInfo( new( new string( 'b', 64 ) ), "image/png", 160, 100, 1000 );
        assets = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( asset.Id, asset );

        return new( )
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Placement = new( new( x, 200 ), 0 ),
            Style = tools.StyleFor( Tool.Image ),
            Size = new( 240, 150 )
        };
    }

    private static RedactionShape Redaction( float x ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x - 10, 190 ), 0 ),
        Style = Session
            .Create( )
            .Tools.StyleFor( Tool.Pen ),
        Area = new( RedactionAreaKind.Rectangle, new( 330, 70 ) ),
        Mode = RedactionMode.Pixelate,
        Strength = 12
    };
}
