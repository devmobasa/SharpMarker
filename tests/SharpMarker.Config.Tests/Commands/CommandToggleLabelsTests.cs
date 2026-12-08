using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>Toggles carry labels for what running them does next, in English and Simplified Chinese, and are found by "toggle" and 切换.</summary>
public sealed class CommandToggleLabelsTests
{
    private static readonly string[] Toggles =
    [
        "toolbar.toggle-toolbar", "present.toggle-status-bar", "present.toggle-floating-badge", "present.toggle-zoom-chip", "present.toggle-presenter-timer",
        "present.toggle-input-hud", "present.toggle-click-highlights", "present.toggle-laser-pointer", "present.toggle-spotlight",
        "present.toggle-highlight-pointer",
        "present.toggle-presenter-mode", "present.toggle-focus-mode", "present.toggle-passthrough", "present.passthrough-draw-toggle",
        "present.toggle-stroke-halo", "present.toggle-smart-guides", "zoom.toggle-freeze", "zoom.toggle-freeze-monitor", "zoom.toggle-zoom-lock",
        "background.toggle-whiteboard", "background.toggle-blackboard", "boards.pin-board", "tool.eraser-mode", "style.toggle-fill",
        "style.text-bold", "style.text-italic", "style.text-halo",
        "palette.toggle-multi-monitor", "palette.toggle-page-per-monitor",
        "arrow.toggle-numbered-arrows", "palette.toggle-reduced-motion", "palette.toggle-palette-landing", "palette.toggle-palette-notices",
        "tool.shape-pen", "present.pause-presenter-timer"
    ];

    [Fact]
    public void ExactlyTheListedTogglesCarryTwoDistinctLabelsAndTheToggleAliases( )
    {
        var toggles = CommandSpecifications.All
            .Where( command => command.Toggle is not null )
            .ToArray( );

        Assert.Equal( Toggles.Order( StringComparer.Ordinal ), toggles.Select( command => command.Id.Value ).Order( StringComparer.Ordinal ) );
        foreach ( var command in toggles )
        {
            Assert.False( string.IsNullOrWhiteSpace( command.Toggle!.WhileOff ), command.Id.Value );
            Assert.False( string.IsNullOrWhiteSpace( command.Toggle.WhileOn ), command.Id.Value );
            Assert.NotEqual( command.Toggle.WhileOff, command.Toggle.WhileOn );
            Assert.Equal( "toggle 切换", command.InvariantAliases );
        }
    }

    [Fact]
    public void TheStableLabelsKeywordsAndStatusBarLabelsAreUnchangedForHelpSettingsAndTheCommandLine( )
    {
        var status = CommandSpecifications.All.Single( command => command.Id.Value == "present.toggle-status-bar" );
        var toolbar = CommandSpecifications.All.Single( command => command.Id.Value == "toolbar.toggle-toolbar" );

        Assert.Equal( "Status bar", status.Label );
        Assert.Equal( "", status.Keywords );
        Assert.Equal( new ToggleLabels( "Show status bar", "Hide status bar" ), status.Toggle );
        Assert.Equal( "Toggle toolbar", toolbar.Label );
        Assert.Equal( "show hide floating", toolbar.Keywords );
        Assert.Equal( "Hide status bar", status.Toggle!.For( true ) );
        Assert.Equal( "Show status bar", status.Toggle.For( false ) );
    }

    [Fact]
    public void ChineseTranslatesBothLabelsOfEveryToggleAndKeepsItsKeywords( )
    {
        var english = EnglishCommandText.Instance.Entries;
        var chinese = new SimplifiedChineseCommandText( ).Entries;
        Assert.Equal( "状态栏 显示 隐藏", chinese[new( "present.toggle-status-bar" )].Keywords );
        foreach ( var (id, source) in english )
        {
            var translated = chinese[id];
            if ( source.Toggle is null )
            {
                Assert.Null( translated.Toggle );

                continue;
            }

            Assert.NotNull( translated.Toggle );
            Assert.NotEqual( source.Toggle.WhileOff, translated.Toggle.WhileOff );
            Assert.NotEqual( source.Toggle.WhileOn, translated.Toggle.WhileOn );
            Assert.NotEqual( translated.Toggle.WhileOff, translated.Toggle.WhileOn );
            Assert.Contains( translated.Toggle.WhileOff, character => character is >= '\u3400' and <= '\u9fff' );
            Assert.Contains( translated.Toggle.WhileOn, character => character is >= '\u3400' and <= '\u9fff' );
        }
    }

    [Fact]
    public void TransformedCataloguesTransformTheToggleLabelsToo( )
    {
        var transformed = new EnglishCommandText( value => "[" + value + "]" ).Entries;
        var toggle = transformed[new( "present.toggle-status-bar" )].Toggle;

        Assert.Equal( new ToggleLabels( "[Show status bar]", "[Hide status bar]" ), toggle );
    }
}
