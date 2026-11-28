using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class SimplifiedChineseChromeTests
{
    [Theory]
    [InlineData( 1f )]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void StatusActionsAndEveryRadialGroupKeepReadableCaptionsAndHitTargets( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( ( int ) (LocalNames.Width * scale), ( int ) (LocalNames.Height * scale) );
        var errors = new HashSet<string>( StringComparer.Ordinal );
        var audit = new ChromeAudit( text, composer, target, scale, errors, _exportNames, LocalImages.NavigationScenario );
        (StatusAction Action, string Owner)[] actions =
        [
            (StatusAction.Background, "toolbar-popup"), (StatusAction.Color, "picker"), (StatusAction.Tools, "radial-menu"),
            (StatusAction.Style, "radial-menu"), (StatusAction.Scenes, "boards"), (StatusAction.Help, "help")
        ];
        foreach ( var (action, owner) in actions )
        {
            var english = OpenStatusAction( text, UiText.English, action );
            var chinese = OpenStatusAction( text, UiText.SimplifiedChinese, action );
            Assert.Contains( chinese.Build( ), node => node.Key.Owner.StartsWith( owner, StringComparison.Ordinal ) );
            PaintAndCompare( audit, english, chinese, "status-action-" + action, owner );
        }

        for ( var index = 0; index < RadialMenuLayout.SliceCount; index++ )
        {
            var english = OpenRadialGroup( text, UiText.English, index );
            var chinese = OpenRadialGroup( text, UiText.SimplifiedChinese, index );
            PaintAndCompare( audit, english, chinese, "radial-group-" + index, "radial-menu" );
        }

        Assert.True( errors.Count == 0, string.Join( Environment.NewLine, errors.Order( ) ) );
    }

    private static InteractionController OpenStatusAction( SkiaTextLayoutEngine text, UiText uiText, StatusAction action )
    {
        var app = Start( text, uiText );
        app.Execute( CommandNames.ToggleWhiteboard );
        app.Execute( CommandNames.NewScene );
        app.Execute( CommandNames.EnterPenMode );
        var status = Assert.Single( app.Build( ).Select( node => node.Payload ).OfType<StatusVisual>( ) );
        Click( app, Assert.Single( status.Parts, part => part.Segment.Action == action ).Hit.Center );

        return app;
    }

    private static InteractionController OpenRadialGroup( SkiaTextLayoutEngine text, UiText uiText, int index )
    {
        var app = Start( text, uiText );
        var center = new Point2( LocalNavigation.CenterX, LocalNavigation.CenterY );
        app.Execute( CommandNames.ToggleRadialMenu, anchor: center );
        var middle = (RadialMenuLayout.ToolRingInnerRadius + RadialMenuLayout.ToolRingOuterRadius) / 2;
        var point = RadialMenuLayout.At( center, index * RadialMenuLayout.ToolWedgeAngle, middle );
        app.Handle( new PointerMoved( 0, point, PointerButtons.None, Modifiers.None ) );
        var radial = Assert.Single( app.Build( ).Select( node => node.Payload ).OfType<RadialMenuVisual>( ) );
        if ( radial.Tools[index].Opens )
        {
            Assert.Equal( index, radial.Expanded );
            Assert.NotEmpty( radial.Children );
        }

        return app;
    }

    private static class LocalNavigation
    {
        internal const float CenterX = 600;

        internal const float CenterY = 400;
    }
}
