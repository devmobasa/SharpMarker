using SharpMarker.Interaction.Runtime.Core;
using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class FindTextPaintingTests( ITestOutputHelper output )
{
    private const int Width = 800;

    private const int Height = 600;

    private const int PageCount = 50;

    private const int DebouncedEntries = 6000;

    private const int ImmediateEntries = 4999;

    private const int Columns = 4;

    private const int ColumnWidth = 150;

    private const int RowHeight = 25;

    private const int SettleMilliseconds = 100;

    /// <summary>The same advisory typing budget as InterfaceLanguageMeasurements.</summary>
    private const double TypingBudgetMs = 100;

    private static readonly Style Ink = new( new( 30, 30, 30 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    [Theory]
    [InlineData( false, 1 )]
    [InlineData( false, 2 )]
    [InlineData( true, 1 )]
    [InlineData( true, 2 )]
    [Trait( "Category", "Linux" )]
    public void FindBarAndCurrentAndOtherMatchesHaveStablePixels( bool chinese, int scale )
    {
        using var text = Engine( );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( Width * scale, Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        var app = Controller( text, chinese );
        app.Execute( "find_text" );
        app.Handle( new TextCommit( 0, chinese ? "中文" : "hello", 0, 0 ) );
        var frame = app.Build( );
        composer.Render( target, frame, app.State.Viewport, scale );

        Assert.Equal( 2, frame.Count( node => node.Payload is FindHighlightVisual ) );
        var current = frame.Single( node => node.Payload is FindHighlightVisual { Current: true } ).Bounds;
        var other = frame.Single( node => node.Payload is FindHighlightVisual { Current: false } ).Bounds;
        var strong = target.GetPixel( ( int ) current.Center.X * scale, ( int ) (current.Top + 3) * scale );
        var faint = target.GetPixel( ( int ) other.Center.X * scale, ( int ) (other.Top + 3) * scale );
        Assert.True( strong.Blue < faint.Blue );
        Assert.True( strong.Red > strong.Blue );
        GoldenTests.Compare( $"find-{(chinese ? "zh-CN" : "en")}-{scale}.png", target );
    }

    [Fact]
    public void NoMatchesFieldHasAnErrorTintAndClosingRemovesEverySearchPixel( )
    {
        using var text = Engine( );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        var app = Controller( text );
        composer.Render( target, app.Build( ), app.State.Viewport );
        var original = target.Bytes;
        app.Execute( "find_text" );
        app.Handle( new TextCommit( 0, "missing", 0, 0 ) );
        var frame = app.Build( );
        composer.Render( target, frame, app.State.Viewport );
        var field = frame.Single( node => node.Payload is InlineTextFieldVisual );
        Assert.True( Assert.IsType<InlineTextFieldVisual>( field.Payload ).Error );
        var pixel = target.GetPixel( ( int ) field.Bounds.Left + 3, ( int ) field.Bounds.Center.Y );
        Assert.True( pixel.Red > pixel.Green );
        app.Handle( new KeyEvent( 0, KeyCode.Escape, "", true, false, Modifiers.None ) );
        composer.Render( target, app.Build( ), app.State.Viewport );
        Assert.Equal( original, target.Bytes );
    }

    [Theory]
    [InlineData( ImmediateEntries )]
    [InlineData( DebouncedEntries )]
    [Trait( "Category", "Measurement" )]
    public void TypingAndPaintingInFiftyPagesStaysWithinThePaletteBudget( int entries )
    {
        using var text = Engine( );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        var time = new ManualTimeProvider( );
        var app = new InteractionController( new AppConfig( ), time, text, new( Width, Height ), LargeSession( entries ) );
        app.Execute( "find_text" );
        app.Build( );
        ClickScope( app );
        app.Handle( new TextCommit( 0, "warmup", 0, 0 ) );
        time.Advance( TimeSpan.FromMilliseconds( SettleMilliseconds ) );
        app.Handle( new Tick( time.GetTimestamp( ) ) );
        composer.Render( target, app.Build( ), app.State.Viewport );
        app.Handle( new KeyEvent( 0, KeyCode.A, "", true, false, Modifiers.Ctrl ) );
        var start = Stopwatch.GetTimestamp( );
        foreach ( var character in "hello" )
        {
            app.Handle( new TextCommit( 0, character.ToString( ), 0, 0 ) );
            var typingFrame = app.Build( );
            composer.Render( target, typingFrame, app.State.Viewport );
            if ( entries == ImmediateEntries )
            {
                Assert.Contains( typingFrame, node => node.Payload is FindHighlightVisual { Current: true } );
                Assert.Contains( typingFrame, node => node.Payload is WidgetVisual { Label: "1/4999" } );
            }
        }

        var typing = Stopwatch.GetElapsedTime( start ).TotalMilliseconds;
        time.Advance( TimeSpan.FromMilliseconds( SettleMilliseconds ) );
        start = Stopwatch.GetTimestamp( );
        app.Handle( new Tick( time.GetTimestamp( ) ) );
        var frame = app.Build( );
        composer.Render( target, frame, app.State.Viewport );
        var settled = Stopwatch.GetElapsedTime( start ).TotalMilliseconds;
        output.WriteLine( Measurement( entries, typing, settled ) );
        Assert.Contains( frame, node => node.Payload is WidgetVisual widget && widget.Label == $"1/{entries}" );
        Assert.InRange( typing, 0, TypingBudgetMs );
        Assert.InRange( settled, 0, TypingBudgetMs );
    }

    private static string Measurement( int entries, double typing, double settled )
    {
        return $"50 pages, {entries} text shapes: five typing frames {typing:F3} ms; " +
               $"settled frame {settled:F3} ms; budget {TypingBudgetMs} ms";
    }

    private static void ClickScope( InteractionController app )
    {
        var point = app
            .Build( )
            .Single( node => node.Key.Owner == "find-text:scope" ).Bounds.Center;
        app.Handle( new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 0, point, MouseButton.Left, false, Modifiers.None ) );
        var field = app
            .Build( )
            .Single( node => node.Key.Owner == "find-text:field" ).Bounds.Center;
        app.Handle( new PointerButton( 0, field, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 0, field, MouseButton.Left, false, Modifiers.None ) );
    }

    private static SkiaTextLayoutEngine Engine( ) => new( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );

    private static InteractionController Controller( ITextLayoutEngine text, bool chinese = false )
    {
        var session = Session.Create( start: BoardId.Whiteboard );
        var scene = session.Document.Active with { Shapes = [Shape( "hello 中文", 180, 200 ), Shape( "HELLO 中文", 400, 320 )] };
        session = session with { Document = session.Document with { Scenes = [scene] } };

        return new( new AppConfig( ), new ManualTimeProvider( ), text, new( Width, Height ), session,
            uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
    }

    private static TextShape Shape( string value, float x, float y ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Style = Ink,
        Text = value,
        TextStyle = new( "Sans", 20 )
    };

    private static Session LargeSession( int entries )
    {
        var session = Session.Create( );
        var pages = ImmutableArray.CreateBuilder<Scene>( );
        var remaining = entries;
        for ( var page = 0; page < PageCount; page++ )
        {
            var shapes = ImmutableArray.CreateBuilder<Shape>( );
            var count = remaining / (PageCount - page);
            remaining -= count;
            for ( var index = 0; index < count; index++ )
            {
                shapes.Add( Shape( "hello 中文", 100 + index % Columns * ColumnWidth, 200 + index / Columns * RowHeight ) );
            }

            pages.Add( Scene.Create( "Page " + page ) with { Shapes = shapes.ToImmutable( ) } );
        }

        var scenes = pages.ToImmutable( );
        session = session with
        {
            Document = session.Document with { Scenes = scenes, ActiveScene = scenes[0].Id },
            Histories = scenes.ToImmutableDictionary( scene => scene.Id, _ => SceneHistory.Empty )
        };

        return session with { Document = session.Document.Activate( scenes[0].Id ) };
    }
}
