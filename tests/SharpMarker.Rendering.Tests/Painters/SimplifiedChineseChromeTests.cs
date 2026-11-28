using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class SimplifiedChineseChromeTests
{
    [Theory]
    [InlineData( 1f )]
    [InlineData( 5f / 3f )]
    [InlineData( 2f )]
    public void AssignedChineseChromeRendersAndFitsTheRealFixedWidthSurfaces( float scale )
    {
        var font = ChineseChromeFixture.Font( );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: font );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( ( int ) (LocalNames.Width * scale), ( int ) (LocalNames.Height * scale) );
        var errors = new HashSet<string>( StringComparer.Ordinal );
        var audit = new ChromeAudit( text, composer, target, scale, errors, _exportNames, LocalImages.AssignedScenario );
        foreach ( var tool in Enum.GetValues<Tool>( ) )
        {
            var session = Session.Create( );
            session = session with { Tools = session.Tools with { CurrentTool = tool } };
            var english = Start( text, UiText.English, session );
            var chinese = Start( text, UiText.SimplifiedChinese, session );
            PaintAndCompare( audit, english, chinese, "tool-" + tool, TestNodeNames.Toolbar );
        }

        foreach ( var session in SelectedShapeSessions( ) )
        {
            var english = Start( text, UiText.English, session );
            var chinese = Start( text, UiText.SimplifiedChinese, session );
            english.Execute( CommandNames.EnterSelectMode );
            chinese.Execute( CommandNames.EnterSelectMode );
            english.Execute( CommandNames.SelectAllObjects );
            chinese.Execute( CommandNames.SelectAllObjects );
            english.Execute( CommandNames.OpenSelectionProperties );
            chinese.Execute( CommandNames.OpenSelectionProperties );
            Assert.Contains( chinese.State.Surfaces.Items, surface => surface.Id.Value == LocalNames.Properties );
            var shape = session.Document.Active.Shapes[0].GetType( ).Name;
            PaintAndCompare( audit, english, chinese, "properties-" + shape, LocalNames.Properties );
        }

        PaintHelpAndMenus( audit );
        PaintTour( audit );
        Assert.True( errors.Count == 0, string.Join( Environment.NewLine, errors.Order( ) ) );
    }

    private static IEnumerable<Session> SelectedShapeSessions( )
    {
        var session = Session.Create( );
        var id = ShapeId.New( );
        var style = session.Tools.StyleFor( Tool.Pen );
        var placement = new Placement( new( 600, 500 ), 0 );
        Shape[] shapes =
        [
            new StrokeShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Points = [new( 0, 0 ), new( 100, 60 )]
            },
            new LineShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                End = new( 100, 60 )
            },
            new ArrowShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                End = new( 100, 60 )
            },
            new RectangleShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Size = new( 100, 60 )
            },
            new EllipseShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Size = new( 100, 60 )
            },
            new CalloutShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Number = 1
            },
            new TextShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Text = "Content",
                TextStyle = session.Tools.Text
            },
            new ImageShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Size = new( 100, 60 )
            },
            new RedactionShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Area = new( RedactionAreaKind.Rectangle, new( 100, 60 ) )
            },
            new PolygonShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Vertices = [new( 0, 0 ), new( 100, 0 ), new( 50, 60 )],
                Generator = new( PolygonGeneratorKind.Regular, 3 )
            }
        ];
        foreach ( var shape in shapes )
        {
            var page = session.Document.Active with { Shapes = [shape] };

            yield return session with { Document = session.Document with { Scenes = [page] } };
        }
    }

    private static InteractionController Start( ITextLayoutEngine text, UiText uiText, Session? session = null ) =>
        new( Scenario.StillToolbar( ), new ManualTimeProvider( ), text, new( LocalNames.Width, LocalNames.Height ), session, uiText: uiText );

    private static void PaintHelpAndMenus( ChromeAudit audit )
    {
        var text = audit.Text;
        var english = Start( text, UiText.English );
        var chinese = Start( text, UiText.SimplifiedChinese );
        english.Execute( CommandNames.ToggleHelp );
        chinese.Execute( CommandNames.ToggleHelp );
        Assert.Contains( chinese.State.Surfaces.Items, surface => surface.Id.Value == LocalNames.Help );
        PaintAndCompare( audit, english, chinese, "help", LocalNames.Help );
        var root = Menu( text, UiText.SimplifiedChinese );
        var panes = root.Build( )
            .Where( node => node.Key.Owner.StartsWith( "menu:", StringComparison.Ordinal ) && node.Payload is WidgetVisual { Opens: true } )
            .Select( node => node.Key )
            .ToArray( );
        Assert.NotEmpty( panes );
        PaintAndCompare( audit, Menu( text, UiText.English ), root, "menu-root", TestNodeNames.Menu );
        foreach ( var pane in panes )
        {
            english = Menu( text, UiText.English );
            chinese = Menu( text, UiText.SimplifiedChinese );
            Click( english, english.Build( ).Single( node => node.Key == pane ).Bounds.Center );
            Click( chinese, chinese.Build( ).Single( node => node.Key == pane ).Bounds.Center );
            var name = "menu-pane-" + pane.Local.ToString( System.Globalization.CultureInfo.InvariantCulture );
            PaintAndCompare( audit, english, chinese, name, TestNodeNames.Menu );
        }
    }

    private static InteractionController Menu( SkiaTextLayoutEngine text, UiText uiText )
    {
        var app = Start( text, uiText );
        Click( app, new( LocalNames.MenuX, LocalNames.MenuY ), MouseButton.Right );

        return app;
    }

    private static void Click( InteractionController app, Point2 point, MouseButton button = MouseButton.Left )
    {
        app.Handle( new PointerButton( 0, point, button, true, Modifiers.None ) );
        app.Handle( new PointerButton( 0, point, button, false, Modifiers.None ) );
    }

    private static void PaintTour( ChromeAudit audit )
    {
        var text = audit.Text;
        for ( var step = 0; step < LocalNames.TourSteps; step++ )
        {
            var english = Start( text, UiText.English );
            var chinese = Start( text, UiText.SimplifiedChinese );
            english.ConfigureOnboarding( new( ) { Step = step } );
            chinese.ConfigureOnboarding( new( ) { Step = step } );
            Assert.Contains( chinese.Build( ), node => node.Payload is TourCardVisual );
            PaintAndCompare( audit, english, chinese, "tour-" + step, "tour" );
        }
    }

    private static void PaintAndCompare( ChromeAudit audit, InteractionController english, InteractionController chinese, string name, string owner )
    {
        var source = english.Build( ).ToDictionary( node => node.Key );
        var nodes = chinese.Build( );
        Assert.Contains( nodes, node => node.Language == UiLanguageNames.SimplifiedChinese );
        foreach ( var node in nodes )
        {
            if ( source.TryGetValue( node.Key, out var original ) )
            {
                AuditNode( audit.Text, original, node, audit.Errors );
            }
        }

        audit.Composer.Render( audit.Target, nodes, chinese.State.Viewport, audit.Scale, forceFull: true );
        Assert.Contains( audit.Target.Bytes, value => value != 0 );
        SaveAudit( audit, english.Build( ), english.State.Viewport, name + "-en", owner );
        SaveAudit( audit, nodes, chinese.State.Viewport, name + "-zh-CN", owner );
    }

    private static partial class LocalNames
    {
        internal const int Width = 1400;

        internal const int Height = 1100;

        internal const int TourSteps = 5;

        internal const float MenuX = 600;

        internal const float MenuY = 250;

        internal const string Properties = "properties";

        internal const string Help = "help";

        internal const string Caption = "Caption";

        internal const string CaptionHint = "CaptionHint";

        internal const string ColorField = "ColorField";
    }
}
