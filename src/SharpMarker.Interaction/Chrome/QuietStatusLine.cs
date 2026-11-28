using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Chrome;

/// <summary>
/// The quiet status line of a monitor without the toolbar: which monitor it is, the board and page it shows, and whether it passes input
/// through. It is read-only and dimmer than the status bar, in the status bar's corner and look, so two monitors on different pages of one
/// board no longer look alike. It shows while the status bar does.
/// </summary>
internal sealed class QuietStatusLine
{
    /// <summary>How far the line rests from the monitor's edges, as the status bar does.</summary>
    private const float Margin = 8;

    private const float MinimumHeight = 24;

    private const float FontLeading = 3;

    /// <summary>How strongly the line is laid over the monitor: dimmer than the status bar it echoes.</summary>
    private const float Opacity = 0.75f;

    /// <summary>
    /// Each monitor's line as last built, with what it was built from: kept while the document, the page, passthrough, the status bar's
    /// options, the size and the language stay the same, so a repaint formats and measures nothing.
    /// </summary>
    private readonly Dictionary<string, Built> _built = new( StringComparer.Ordinal );

    /// <param name="monitor">The monitor's output name, as the status bar names the toolbar's.</param>
    /// <param name="page">The page the monitor keeps of its own, or none when it shows the active page.</param>
    internal DisplayNode? Build( AppState state, string monitor, SceneId? page, bool passesThrough, Size2 size, UiText uiText )
    {
        if ( !state.StatusBarShown || size.Width <= 2 * Margin || size.Height <= 2 * Margin )
        {
            return null;
        }

        if ( _built.TryGetValue( monitor, out var built ) && IsUnchanged( built, state, page, passesThrough, size, uiText ) )
        {
            return built.Node;
        }

        var node = Place( state, Text( state, monitor, page, passesThrough, uiText ), size, uiText );
        _built[monitor] = new( page, passesThrough, state.Session.Document, state.Scene, state.StatusBarOptions, size, uiText, node );

        return node;
    }

    private static bool IsUnchanged( Built built, AppState state, SceneId? page, bool passesThrough, Size2 size, UiText uiText ) =>
        built.Page == page &&
        built.PassesThrough == passesThrough &&
        ReferenceEquals( built.Document, state.Session.Document ) &&
        ReferenceEquals( built.Active, state.Scene ) &&
        ReferenceEquals( built.Options, state.StatusBarOptions ) &&
        built.Size == size &&
        ReferenceEquals( built.Text, uiText );

    private sealed record Built( SceneId? Page, bool PassesThrough, Document Document, Scene Active, PresentationConfig Options, Size2 Size, UiText Text,
        DisplayNode Node );

    /// <summary>The monitor, its page's board, the page's place among the board's pages when there are several, and passthrough.</summary>
    private static string Text( AppState state, string monitor, SceneId? page, bool passesThrough, UiText uiText )
    {
        var document = state.Session.Document;
        var scene = page is { } kept ? document.Scenes.FirstOrDefault( candidate => candidate.Id == kept ) ?? state.Scene : state.Scene;
        var parts = new List<string> { monitor, UiLabels.BoardName( document, scene, uiText.Labels ) };
        var (index, count) = document.PagePlace( scene );
        if ( count > 1 )
        {
            parts.Add( uiText.Status.PagePosition( index + 1, count ) );
        }

        if ( passesThrough )
        {
            parts.Add( uiText.ChromeNotices.Passthrough );
        }

        return string.Join( StatusVisual.Separator, parts );
    }

    /// <summary>The line in the status bar's style, as wide as its text, in the status bar's corner.</summary>
    private static DisplayNode Place( AppState state, string text, Size2 size, UiText uiText )
    {
        var options = state.StatusBarOptions;
        var visual = StatusFormat.Styled( new StatusVisual( text, null ), options );
        var measured = state.ShapeContext.TextLayout.Layout( text, visual.TextStyle, null, uiText.Language );
        var width = MathF.Min( MathF.Ceiling( measured.Size.Width ) + 2 * visual.Padding, size.Width - 2 * Margin );
        var height = MathF.Min( MathF.Max( MinimumHeight, visual.TextStyle.Size + FontLeading + visual.Padding ), size.Height - 2 * Margin );
        var right = options.StatusBarPosition is BadgePosition.TopRight or BadgePosition.BottomRight;
        var top = options.StatusBarPosition is BadgePosition.TopLeft or BadgePosition.TopRight;
        var left = right ? size.Width - Margin - width : Margin;
        var upper = top ? Margin : size.Height - Margin - height;

        var bounds = new Rect2( left, upper, left + width, upper + height );

        return new( new( NodeLayer.Chrome, LocalNames.QuietStatus, 0 ), bounds, NodeSpace.Screen, visual ) { Opacity = Opacity };
    }
}

file static class LocalNames
{
    internal const string QuietStatus = "quiet-status";
}
