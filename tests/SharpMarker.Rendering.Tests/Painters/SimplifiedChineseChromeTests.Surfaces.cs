using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class SimplifiedChineseChromeTests
{
    public static TheoryData<string, float> SurfaceCases
    {
        get
        {
            var cases = new TheoryData<string, float>( );
            foreach ( var name in AuditSurfaces )
            {
                cases.Add( name, 1 );
                cases.Add( name, 2 );
                cases.Add( name, 5f / 3f );
            }

            return cases;
        }
    }

    private static readonly string[] AuditSurfaces =
    [
        "toolbar", "properties", "menu", "palette", "picker", "boards", "help", "toolbar-popup", "sessions", "prompt",
        "eyedropper", "tooltip", "status-bar", "radial-menu", "board-editor", "notice", "tour", "help-search", "palette-search",
        "fonts", "pen-feel", "peek", "review", "hud", "tip", "refusal", "presentation-chips", "recovery", "quick-help"
    ];

    private static readonly HashSet<string> ExtraSurfaces =
    [
        "notice", "tour", "help-search", "palette-search", "fonts", "pen-feel", "peek", "review", "hud", "tip", "refusal",
        "presentation-chips", "recovery", "quick-help"
    ];

    [Theory]
    [MemberData( nameof( SurfaceCases ) )]
    [Trait( "Category", "Linux" )]
    public void CompleteCatalogueSurfacesFitAndRenderAtEveryScale( string name, float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var composer = new FrameComposer( text );
        var (english, size) = Model( name, text, UiText.English );
        var (chinese, _) = Model( name, text, UiText.SimplifiedChinese );
        var errors = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var node in chinese )
        {
            var source = english.FirstOrDefault( candidate => candidate.Key == node.Key );
            if ( source is not null )
            {
                AuditNode( text, source, node, errors );
            }
        }

        Assert.True( errors.Count == 0, string.Join( Environment.NewLine, errors.Order( ) ) );
        AssertFixedWidths( name, chinese );
        using var target = new SKBitmap( ( int ) MathF.Round( size.Width * scale ), ( int ) MathF.Round( size.Height * scale ),
            SKColorType.Rgba8888, SKAlphaType.Premul );
        var owner = AuditOwner( name );
        var audit = new ChromeAudit( text, composer, target, scale, errors, _exportNames, LocalImages.CatalogueScenario );
        Assert.Contains( chinese, node => node.Key.Owner.StartsWith( owner, StringComparison.Ordinal ) );
        SaveAudit( audit, english, new( size ), name + "-en", owner );
        SaveAudit( audit, chinese, new( size ), name + "-zh-CN", owner );
        composer.Render( target, chinese, new( size ), scale, forceFull: true );
        Assert.Contains( target.Bytes, value => value != 0 );
        if ( IsGolden( name ) && scale is 1 or 2 )
        {
            using var crop = Crop( target, chinese, owner, scale );
            GoldenTests.Compare( "zh-CN-" + name + "-" + ( int ) scale + ".png", crop );
        }
    }

    private static bool IsGolden( string name ) =>
        name is "toolbar" or "help" or "palette" or "properties" or "menu" or "radial-menu" or "status-bar" or "notice" or "tour";

    private static string AuditOwner( string name ) => name switch
    {
        "notice" or "refusal" or "status-bar" => "status",
        "help-search" or "quick-help" => "help",
        "palette-search" => "palette",
        "hud" => "input-hud",
        "tip" => "shortcut-tip",
        "presentation-chips" => "zoom-pill",
        "recovery" => "recoveries",
        "tooltip" => "toolbar:tooltip",
        "prompt" => "",
        _ => name
    };

    private static void AssertFixedWidths( string name, System.Collections.Immutable.ImmutableArray<DisplayNode> nodes )
    {
        if ( name is "menu" or "properties" )
        {
            var panel = Assert.Single( nodes, node => node.Key.Owner == name + ":panel" );
            Assert.Equal( name == "menu" ? 368 : 304, panel.Bounds.Width );
        }

        if ( name == "tour" )
        {
            var card = Assert.Single( nodes.Select( node => node.Payload ).OfType<TourCardVisual>( ) );
            Assert.Equal( 320, card.Panel.Width );
        }
    }

    private static (System.Collections.Immutable.ImmutableArray<DisplayNode> Frame, Size2 Size) Model(
        string name, SkiaTextLayoutEngine text, UiText uiText )
    {
        if ( !ExtraSurfaces.Contains( name ) )
        {
            return GoldenTests.Model( name, text, uiText );
        }

        var size = new Size2( 960, 800 );
        var config = Scenario.StillToolbar( new( ) { InputHud = new( ) { Enabled = name == "hud" } } );
        var time = new ManualTimeProvider( );
        var app = new InteractionController( config, time, text, size, uiText: uiText );
        OpenExtra( app, time, name );

        return (app.Build( ), size);
    }

    private static void OpenExtra( InteractionController app, ManualTimeProvider time, string name )
    {
        switch ( name )
        {
            case "notice":
                app.ReportPlatformNotice( PlatformNoticeId.ScaleChanged );
                Assert.False( string.IsNullOrEmpty( app.State.Notices.Text ) );

                break;
            case "refusal":
                app.Execute( CommandNames.Undo );
                Assert.False( string.IsNullOrEmpty( app.State.Notices.Text ) );

                break;
            case "recovery":
                app.ShowRecoveryNotice( 2 );

                break;
            case "tour":
                app.ConfigureOnboarding( new( ) );

                break;
            case "help-search" or "palette-search":
                app.Execute( name == "help-search" ? CommandNames.ToggleHelp : CommandNames.OpenCommandPalette );
                app.Handle( new TextCommit( 0, "color", 0, 0 ) );
                time.Advance( TimeSpan.FromSeconds( 2 ) );
                app.Handle( new Tick( time.GetTimestamp( ) ) );

                break;
            case "quick-help":
                app.Execute( CommandNames.ToggleQuickHelp );

                break;
            case "fonts":
                app.ConfigureFonts( new( [new( "Sans" ), new( "Serif" )] ) );
                app.Execute( CommandNames.EnterTextMode );
                app.Execute( CommandNames.OpenFontPicker );

                break;
            case "pen-feel":
                ClickOwner( app, "toolbar:pen-feel" );

                break;
            case "peek":
                app.Execute( CommandNames.ToggleWhiteboard );
                app.Execute( CommandNames.NewScene );
                app.Execute( CommandNames.ReturnToTransparent );
                app.Execute( CommandNames.PeekBoards );
                time.Advance( TimeSpan.FromMilliseconds( 300 ) );
                app.Handle( new Tick( time.GetTimestamp( ) ) );

                break;
            case "review":
                var outcome = app.Execute( CommandNames.ReviewCanvasPng );
                var request = Assert.Single( outcome.Effects.OfType<StartReviewPreparation>( ) );
                var image = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => new( 240, 245, 250 ) );
                app.Handle( new Completed( 0, request.Operation,
                    OperationCompletion.Of( new ReviewImage( image, image, 400, 300,
                        new DiagnosticWorkerNotice( "Canvas" ) ) ) ) );

                break;
            case "hud":
                app.Handle( new KeyEvent( 0, KeyCode.F12, "", true, false, Modifiers.None ) );

                break;
            case "presentation-chips":
                var freeze = Assert.Single( app.Execute( CommandNames.ToggleFreeze ).Effects.OfType<CaptureBackground>( ) );
                var background = new FrozenBackground( new( new string( 'a', 64 ) ), true );
                app.Handle( new Completed( 0, freeze.Operation,
                    OperationCompletion.Of( new FrozenCaptured( app.State.Scene.Id, background, ReadOnlyMemory<byte>.Empty ) ) ) );
                time.Advance( TimeSpan.FromSeconds( 9 ) );
                app.Handle( new Tick( time.GetTimestamp( ) ) );

                break;
            case "tip":
                app.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed } );
                for ( var index = 0; index < 3; index++ )
                {
                    Click( app, new( 400, 400 ) );
                    ClickOwner( app, "toolbar:edit.undo" );
                }

                break;
        }
    }

    private static void ClickOwner( InteractionController app, string owner ) =>
        Click( app, Assert.Single( app.Build( ), node => node.Key.Owner == owner ).Bounds.Center );
}
