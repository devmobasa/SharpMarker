using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;
using SkiaSharp;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Rendering.Tests;

[Trait( "Category", "Linux" )]
public sealed partial class GoldenTests
{
    public static TheoryData<string, int> Cases
    {
        get
        {
            var cases = new TheoryData<string, int>( );
            string[] names =
            [
                "pen", "highlighter", "line", "arrow", "arrow-curved", "arrow-pointy", "arrow-numbered",
                "rectangle", "ellipse", "callout", "text", "image", "polygon",
                "redaction-secure", "redaction-blackout", "redaction-blur", "redaction-pixelate",
                "toolbar", "toolbar-hints", "properties", "menu", "palette", "picker", "boards", "boards-hints", "boards-narrow", "help", "toolbar-popup",
                "sessions", "prompt", "widgets", "presentation", "text-edit", "eyedropper", "tooltip", "status-bar", "radial-menu", "palette-landing",
                "board-editor"
            ];

            foreach ( var name in names )
            {
                cases.Add( name, 1 );
                cases.Add( name, 2 );
            }

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void EveryShapeAndComponentHasStablePixels( string name, int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var image = ScenePngBuilder.Image( 40, 30, PngColor.Rgba, ( x, y ) => new( ( byte ) (x * 6), ( byte ) (y * 8), 150 ) );
        using var composer = new FrameComposer( text, _ => image );
        var (frame, size) = Model( name, text );
        using var actual = new SKBitmap( ( int ) size.Width * scale, ( int ) size.Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( actual, frame, new( size ), scale );
        AssertLayoutContracts( frame, size, text );
        AssertPaintedProperties( name, actual, scale );

        Compare( name + "-" + scale + ".png", actual );
    }

    [Theory]
    [InlineData( "properties" )]
    [InlineData( "boards" )]
    [InlineData( "help" )]
    [InlineData( "sessions" )]
    public void FinishedPanelsHaveStableFractionalScalePixels( string name )
    {
        const float scale = 5f / 3f;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var (frame, size) = Model( name, text );
        using var actual = new SKBitmap( ( int ) MathF.Round( size.Width * scale ), ( int ) MathF.Round( size.Height * scale ), SKColorType.Bgra8888,
            SKAlphaType.Premul );

        composer.Render( actual, frame, new( size ), scale );
        AssertLayoutContracts( frame, size, text );
        Compare( name + "-fractional.png", actual );
    }

    private static void AssertPaintedProperties( string name, SKBitmap actual, int scale )
    {
        // Independent visible contracts: these literal colours and coverage ranges are not read from the fixture's shape/style.
        SKColor? expected = name switch
        {
            "pen" => new( 200, 20, 80 ),
            "highlighter" => new( 252, 243, 187 ),
            "callout" => new( 255, 64, 64 ),
            "ellipse" => new( 80, 180, 90 ),
            "polygon" => new( 30, 150, 160 ),
            _ => null
        };

        if ( expected is not { } colour )
        {
            return;
        }

        var count = 0;
        for ( var y = 95 * scale; y < 240 * scale; y++ )
        {
            for ( var x = 115 * scale; x < 280 * scale; x++ )
            {
                var pixel = actual.GetPixel( x, y );
                if ( Math.Abs( pixel.Red - colour.Red ) <= 1 &&
                     Math.Abs( pixel.Green - colour.Green ) <= 1 &&
                     Math.Abs( pixel.Blue - colour.Blue ) <= 1 &&
                     pixel.Alpha == 255 )
                {
                    count++;
                }
            }
        }

        Assert.True( count > 200 * scale * scale, name + " must paint its specified colour over a visible area." );
        if ( name == "callout" )
        {
            Assert.Equal( SKColors.White, actual.GetPixel( 177 * scale, 140 * scale ) );
        }
    }

    private static void AssertLayoutContracts( ImmutableArray<DisplayNode> frame, Size2 size, ITextLayoutEngine text )
    {
        Assert.All( frame.Where( node => node is { Space: NodeSpace.Screen, Payload: WidgetVisual } ), node =>
        {
            Assert.True( node.Bounds.Left >= 0 && node.Bounds.Right <= size.Width );
            Assert.True( node.Bounds.Top >= 0 && node.Bounds.Bottom <= size.Height );
        } );

        var document = frame
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .FirstOrDefault( );

        if ( document?.Nodes.LastOrDefault( )
                ?.Payload is TextShape label )
        {
            Assert.True( text.Layout( label.Text, label.TextStyle, label.WrapWidth )
                             .Lines.Length >
                         2, "The fixture must soft-wrap." );
        }
    }

    internal static (ImmutableArray<DisplayNode> Frame, Size2 Size) Model( string name, ITextLayoutEngine text, UiText? uiText = null )
    {
        if ( name == "widgets" )
        {
            var builder = new DisplayListBuilder( );
            WidgetKind[] kinds =
            [
                WidgetKind.Button, WidgetKind.Toggle, WidgetKind.Swatch, WidgetKind.Slider, WidgetKind.TextField, WidgetKind.Tooltip, WidgetKind.Separator,
                WidgetKind.Handle, WidgetKind.Marquee, WidgetKind.Caret
            ];
            string[] labels = ["Button", "Toggle", "Swatch", "Slider", "TextField", "Tooltip", "Separator", "handle", "marquee", "caret"];
            for ( var i = 0; i < kinds.Length; i++ )
            {
                var visual = new WidgetVisual( kinds[i], labels[i], Focused: i % 3 == 0, Pressed: i == 0, Value: 12,
                    Slider: i == 3 ? new( 1, 50, 0.52f, 1, [5, 10, 20], SharpMarker.Interaction.Widgets.SliderCurve.Width ) { Readout = "12px" } : null )
                {
                    Checked = i == 1,
                    Color = i == 2 ? new Rgba( 80, 190, 80, 130 ) : null,
                    Hovered = i == 5
                };

                builder.Add( new( new( NodeLayer.Chrome, "widget:" + i, 0 ), new( 20, 10 + i * 27, 280, 34 + i * 27 ), NodeSpace.Screen, visual ) );
            }

            builder.Add( new( new( NodeLayer.Chrome, "status", 0 ), new( 0, 280, 400, 300 ), NodeSpace.Screen, new StatusVisual( "● Pen · 6 px", "Saved" ) ) );

            return (builder.Build( ), new( 400, 300 ));
        }

        if ( name == "presentation" )
        {
            return (ComposerTests
                .Frame( [ComposerTests.Box( 70, 80 )] )
                .Add( new( new( NodeLayer.Presentation, "spotlight", 0 ), new( 0, 0, 400, 300 ), NodeSpace.Screen,
                    new PresentationVisual( PresentationKind.Spotlight, new( 170, 160 ), 80, 0.65f ) ) )
                .Add( new( new( NodeLayer.Presentation, "laser", 0 ), new( 260, 60, 290, 90 ), NodeSpace.Screen,
                    new PresentationVisual( PresentationKind.Laser, new( 275, 75 ), 10, 1 ) ) )
                .Add( new( new( NodeLayer.Presentation, "click", 0 ), new( 240, 190, 320, 270 ), NodeSpace.Screen,
                    new PresentationVisual( PresentationKind.Click, new( 280, 230 ), 30, 0.8f ) ) ), new( 400, 300 ));
        }

        string[] panels =
        [
            "toolbar", "toolbar-hints", "properties", "menu", "palette", "picker", "boards", "boards-hints", "boards-narrow", "help",
            "toolbar-popup", "sessions", "prompt",
            "text-edit", "eyedropper", "tooltip", "status-bar", "radial-menu", "palette-landing", "board-editor"
        ];

        if ( panels.Contains( name ) )
        {
            var session = Session.Create( );
            session = session with
            {
                Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [ComposerTests.Box( 200, 230 )] }] }
            };

            var time = new ManualTimeProvider( );
            var size = name == "boards-narrow" ? new Size2( 640, 480 ) : new Size2( 800, 600 );
            var app = new InteractionController( new AppConfig( ), time, text, size, session, uiText: uiText );
            app.Execute( CommandNames.EnterSelectMode );
            app.Execute( CommandNames.SelectAllObjects );
            switch ( name )
            {
                case "text-edit":
                    app.Execute( CommandNames.EnterTextMode );
                    app.Handle( new PointerButton( 0, new( 300, 300 ), MouseButton.Left, true, Modifiers.None ) );
                    app.Handle( new PointerButton( 0, new( 300, 300 ), MouseButton.Left, false, Modifiers.None ) );
                    app.Handle( new TextCommit( 0, "office café\nshort", 0, 0 ) );
                    app.Handle( new TextPreedit( 0, " preedit", 0, 8 ) );

                    break;
                case "eyedropper":
                    app.OpenColorPicker( );
                    app.BeginEyedropper( );

                    break;
                case "tooltip":
                    var grip = app
                        .Build( )
                        .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip );

                    app.Handle( new PointerMoved( 0, grip.Bounds.Center, PointerButtons.None, Modifiers.None ) );

                    break;
                case "sessions":
                    app.ConfigureSessions( new( "Demonstration", Recent: [new( "Earlier session", "example-token" )], FileOperationsAvailable: false ) );
                    app.Execute( CommandNames.OpenSessionPanel );

                    break;
                case "properties":
                    app.Execute( CommandNames.OpenSelectionProperties, anchor: new( 320, 160 ) );

                    break;
                case "menu":
                    app.Handle( new PointerButton( 0, new( 250, 180 ), MouseButton.Right, true, Modifiers.None ) );

                    break;
                case "palette":
                    app.Execute( CommandNames.OpenCommandPalette );
                    time.Advance( TimeSpan.FromMilliseconds( 1100 ) );

                    break;
                case "palette-landing":
                    // Halfway down, with the flames still lit and the smoke spreading.
                    app.Execute( CommandNames.OpenCommandPalette );
                    time.Advance( TimeSpan.FromMilliseconds( 220 ) );

                    break;
                case "picker":
                    app.OpenColorPicker( );

                    break;
                case "boards" or "boards-narrow" or "boards-hints":
                    // A pinned Whiteboard with two pages, the second shown, beside the live desktop's board and an empty Blackboard.
                    app.Execute( CommandNames.ToggleWhiteboard );
                    app.Execute( CommandNames.NewScene );
                    app.Execute( CommandNames.PinBoard );
                    app.Execute( CommandNames.ToggleSceneList );

                    // Once the notice pinning left has gone, the footer shows the panel's keys.
                    time.Advance( TimeSpan.FromSeconds( 7 ) );
                    app.Handle( new Tick( time.GetTimestamp( ) ) );

                    break;
                case "help":
                    app.Execute( CommandNames.ToggleHelp );

                    break;
                case "toolbar-popup":
                    app.OpenToolbarMenu( TokenNames.Settings, new( 250, 84, 280, 100 ) );

                    break;
                case "prompt":
                    app.Execute( CommandNames.RenameScene );

                    break;
                case "board-editor":
                    app.Execute( CommandNames.ToggleWhiteboard );
                    app.Execute( CommandNames.EditBoard );

                    break;
                case "status-bar":
                    app.Execute( CommandNames.ToggleWhiteboard );
                    app.Execute( CommandNames.NewScene );
                    app.Execute( CommandNames.EnterPenMode );
                    var line = Assert.IsType<StatusVisual>( app
                        .Build( )
                        .Single( node => node.Key.Owner == TestNodeNames.Status )
                        .Payload );

                    var dot = line.Parts.Single( part => part.Segment.Action == StatusAction.Color ).Hit;

                    app.Handle( new PointerMoved( 0, dot.Center, PointerButtons.None, Modifiers.None ) );

                    break;
                case "radial-menu":
                    // The Shapes group open, with the pointer on its Rectangle.
                    app.Execute( CommandNames.EnterPenMode );
                    app.Execute( CommandNames.ToggleRadialMenu, anchor: new( 400, 300 ) );
                    app.Handle( new PointerMoved( 0, new( 472, 300 ), PointerButtons.None, Modifiers.None ) );
                    app.Handle( new PointerMoved( 0, new( 503, 225 ), PointerButtons.None, Modifiers.None ) );

                    break;
            }

            if ( name is "tooltip" or "status-bar" )
            {
                time.Advance( TimeSpan.FromSeconds( 1 ) );
                app.Handle( new Tick( time.GetTimestamp( ) ) );
            }

            ApplyHoldHints( name, app, time );
            var frame = app.Build( );
            var owner = name switch
            {
                "toolbar-popup" => "toolbar-popup",
                "prompt" => "rename",
                "text-edit" => "text-caret",
                "tooltip" => "toolbar:tooltip",
                "status-bar" => "status:tooltip",
                "boards-narrow" or "boards-hints" => "boards",
                "toolbar-hints" => "toolbar",
                _ => name
            };

            Assert.Contains( frame, node => node.Key.Owner.StartsWith( owner, StringComparison.Ordinal ) );

            return (frame, size);
        }

        return (ComposerTests.Frame( [ComposerTests.Box( 90, 110, new( 100, 150, 190 ) ), Shape( name )] ), new( 400, 300 ));
    }

    private static Shape Shape( string name )
    {
        if ( name.StartsWith( "redaction-", StringComparison.Ordinal ) )
        {
            var mode = name switch
            {
                "redaction-blur" => RedactionMode.Blur,
                "redaction-pixelate" => RedactionMode.Pixelate,
                "redaction-blackout" => RedactionMode.BlackOut,
                _ => RedactionMode.Secure
            };

            return RedactionPaintingTests.Shape( mode ) with
            {
                Placement = new( new( 100, 120 ), .12f ),
                Area = new( RedactionAreaKind.Rectangle, new( 130, 100 ) )
            };
        }

        var prototype = ComposerTests.Box( 150, 140 );
        var id = ShapeId.New( );
        var placement = new Placement( new( 150, 140 ), 0.12f );
        var style = prototype.Style with { Width = 6, Fill = null };

        return name switch
        {
            "pen" or "highlighter" => new StrokeShape
            {
                Id = id,
                Placement = placement,
                Style = style with
                {
                    Stroke = name == "highlighter" ? new Rgba( 255, 230, 70 ) : style.Stroke,
                    Width = name == "highlighter" ? 16 : 6,
                    Opacity = name == "highlighter" ? 0.35f : 1
                },
                Kind = name == "highlighter" ? StrokeKind.Highlighter : StrokeKind.Pen,
                Points = [new( 0, 0 ), new( 20, 10 ), new( 45, -12 ), new( 90, 20 )]
            },
            "line" => new LineShape
            {
                Id = id,
                Placement = placement,
                Style = style,
                End = new( 120, 50 )
            },
            "arrow" or "arrow-curved" or "arrow-pointy" or "arrow-numbered" => new ArrowShape
            {
                Id = id,
                Placement = placement,
                Style = style,
                End = new( 120, 30 ),
                ArrowStyle = name == "arrow-pointy" ? ArrowStyle.Pointy : name == "arrow" ? ArrowStyle.Standard : ArrowStyle.Curved,
                Bend = 0.4f,
                Heads = ArrowHeads.Both,
                Label = name == "arrow-numbered" ? 3 : null
            },
            "rectangle" => prototype with { Placement = placement, CornerRadius = 12, Style = style with { Fill = new Rgba( 100, 150, 190 ) } },
            "ellipse" => new EllipseShape
            {
                Id = id,
                Placement = placement,
                Style = style with { Fill = new Rgba( 80, 180, 90 ) },
                Size = new( 100, 70 )
            },
            "callout" => new CalloutShape
            {
                Id = id,
                Placement = placement,
                Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Callout ),
                Radius = 28,
                Number = 12
            },
            "text" => new TextShape
            {
                Id = id,
                Placement = placement,
                Style = style,
                Text = "office café\ne\u0301 and this line really wraps",
                TextStyle = new( "Sans", 24, Halo: true, Background: new Rgba( 248, 220, 150 ) ),
                WrapWidth = 170
            },
            "image" => new ImageShape
            {
                Id = id,
                Placement = placement,
                Style = style,
                Size = new( 120, 90 ),
                Asset = new( new string( 'a', 64 ) )
            },
            "polygon" => new PolygonShape
            {
                Id = id,
                Placement = placement,
                Style = style with { Fill = new Rgba( 30, 150, 160 ) },
                Vertices = [new( 0, 70 ), new( 50, 0 ), new( 100, 70 )],
                Generator = new( PolygonGeneratorKind.Triangle )
            },
            _ => throw new ArgumentException( "Unknown approved golden kind.", nameof( name ) )
        };
    }

    internal static void Compare( string name, SKBitmap actual, int? foreignPixels = null )
    {
        using var actualImage = SKImage.FromBitmap( actual );
        var output = Environment.GetEnvironmentVariable( "WAYSCRIBER_GOLDEN_OUTPUT" );
        if ( output is not null )
        {
            Directory.CreateDirectory( output );
            File.WriteAllBytes( Path.Combine( output, name ), actualImage
                .Encode( )
                .ToArray( ) );

            return;
        }

        var expectedPath = Path.Combine( AppContext.BaseDirectory, "Fixtures", "Rendering", name );
        Assert.True( File.Exists( expectedPath ), "Missing approved render fixture " + name );
        using var expected = SKBitmap.Decode( expectedPath, actual.Info );
        Assert.Equal( expected.Info, actual.Info );
        if ( name is "presentation-1.png" or "presentation-2.png" )
        {
            Assert.Equal( expected.Bytes, actual.Bytes );

            return;
        }

        if ( !GoldenTiles.Accepts( expected, actual, foreignPixels ) )
        {
            var worst = GoldenTiles.Worst( expected, actual );
            var folder = Path.Combine( AppContext.BaseDirectory, "render-failures", Path.GetFileNameWithoutExtension( name ) );
            Directory.CreateDirectory( folder );
            File.Copy( expectedPath, Path.Combine( folder, "expected.png" ), true );
            File.WriteAllBytes( Path.Combine( folder, "actual.png" ), actualImage
                .Encode( )
                .ToArray( ) );

            using var diff = new SKBitmap( actual.Info );
            for ( var y = 0; y < actual.Height; y++ )
            {
                for ( var x = 0; x < actual.Width; x++ )
                {
                    diff.SetPixel( x, y, actual.GetPixel( x, y ) == expected.GetPixel( x, y ) ? SKColors.Black : SKColors.Magenta );
                }
            }

            using var diffImage = SKImage.FromBitmap( diff );
            File.WriteAllBytes( Path.Combine( folder, "diff.png" ), diffImage
                .Encode( )
                .ToArray( ) );

            Assert.Fail( $"{name}: {worst.Pixels} pixels outside channel tolerance {GoldenTiles.ChannelTolerance} in the tile at " +
                         $"{worst.Left},{worst.Top}, {GoldenTiles.Total( expected, actual )} in all; expected/actual/diff: {folder}" );
        }
    }
}
