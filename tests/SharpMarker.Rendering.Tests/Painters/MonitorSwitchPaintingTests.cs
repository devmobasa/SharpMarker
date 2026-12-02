using SharpMarker.Config;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Trait( "Category", "Linux" )]
public sealed class MonitorSwitchPaintingTests
{
    private const int Width = 1000;

    private const int Height = 700;

    private const string RenderDirectory = "/tmp/monitor-switches";

    [Theory]
    [InlineData( false, 2 )]
    [InlineData( true, 2 )]
    [InlineData( false, 1 )]
    [InlineData( true, 1 )]
    public void MonitorSwitchesRenderInBothLanguagesIncludingTheUnavailableReason( bool chinese, int monitors )
    {
        // Text
        using var text = new SkiaTextLayoutEngine( ChineseChromeFixture.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;

        // Palette
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false, UseSeveralMonitors = true }, Toolbar = new( ) { Visible = false } };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( Width, Height ), uiText: ui );
        app.ConfigureOutputs( "A", monitors );

        app.Execute( CommandNames.OpenCommandPalette );
        app.Handle( new TextCommit( 0, chinese ? "多 显示器 页面" : "several", 0, 0 ) );

        var labels = MonitorLabels( chinese );
        var frame = app.Build( );

        var nodes = frame
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual row && labels.Contains( row.Label ) );

        var target = nodes.First( ).Bounds.Center;
        app.Handle( new PointerMoved( 0, target, PointerButtons.None, Modifiers.None ) );

        frame = app.Build( );
        var rows = SwitchRows( frame, labels );
        Assert.Equal( 3, rows.Length );
        Assert.All( rows, row => Assert.Equal( monitors > 1, row.Enabled ) );
        if ( monitors == 1 )
        {
            var hint = ( WidgetVisual ) frame.Single( node => node.Key.Owner == "palette:hint" ).Payload;
            Assert.Contains( chinese ? "需要另一个显示器" : "Needs a second monitor", hint.Label, StringComparison.Ordinal );
        }

        // Render
        using var composer = FrameComposer.ForController( app, _ => null, stop: TestContext.Current.CancellationToken );
        using var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );

        composer.Render( bitmap, frame, app.State.Viewport );

        var name = $"monitor-switches-{ui.Language}-{monitors}-1x.png";
        Directory.CreateDirectory( RenderDirectory );
        using var image = SKImage.FromBitmap( bitmap );
        using var encoded = image.Encode( );
        File.WriteAllBytes( Path.Combine( RenderDirectory, name ), encoded.ToArray( ) );
        GoldenTests.Compare( name, bitmap );
    }

    private static WidgetVisual[] SwitchRows( IEnumerable<DisplayNode> frame, string[] labels ) => frame
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Where( row => labels.Contains( row.Label ) )
        .ToArray( );

    private static string[] MonitorLabels( bool chinese )
    {
        if ( chinese )
        {
            return ["禁止切换显示器", "绘图范围 ›", "在每个显示器上分别选择页面"];
        }

        return ["Disable monitor switching", "Drawing area ›", "Choose pages separately on each monitor"];
    }
}
