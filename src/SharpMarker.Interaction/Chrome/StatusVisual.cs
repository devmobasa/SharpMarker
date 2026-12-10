using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Host;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Chrome;

/// <summary>What a status segment opens or toggles when clicked, as the chips of wayscriber's status bar do.</summary>
public enum StatusAction
{
    None, Scenes, Background, Color, Tools, Style, ClickHighlights, Toolbar, Help, Board, Colors, ActiveOutput, About, SpotlightMagnification, Activity,
    Palette, WaitingMessages, WhatsNew
}

/// <summary>
/// One piece of the status line. The colour dot is painted in its colour instead of its "●" label and joins the tool after it with a
/// space instead of a separator; without a colour it stays the plain bullet.
/// </summary>
public sealed record StatusSegment( string Label, StatusAction Action = StatusAction.None, string? Tooltip = null )
{
    internal const string DotLabel = "●";

    public Rgba? Color { get; init; }

    public bool IsDot { get; init; }
}

/// <summary>A laid-out segment: its text or dot starts at <paramref name="X"/>, and a click anywhere in <paramref name="Hit"/> is its.</summary>
public sealed record StatusPart( StatusSegment Segment, float X, float Width, Rect2 Hit );

public sealed record StatusVisual( string Text, string? Notice )
{
    /// <summary>What stands between two segments.</summary>
    public const string Separator = " · ";

    /// <summary>The style the status pill is measured and painted in.</summary>
    public static TextStyle Font { get; } = new( FontNames.Sans, 13, 600 );

    public TextStyle TextStyle { get; init; } = Font;

    public float Padding { get; init; } = StatusBarNames.DefaultPadding;

    public float DotRadius { get; init; } = StatusBarNames.DefaultDotRadius;

    public Rgba? Background { get; init; }

    public Rgba? TextColor { get; init; }

    internal string? ReleaseCue { get; init; }

    /// <summary>The painted line: a notice leads the status text.</summary>
    public string Line => Notice is { } notice ? notice + (Text.Length > 0 ? " · " + Text : "") : Text;

    /// <summary>The status text's pieces, in order; <see cref="Text"/> joins them.</summary>
    public ImmutableArray<StatusSegment> Segments { get; init; } = [];

    /// <summary>The pieces the status bar placed, notice first; without them the painter fits <see cref="Line"/> into the pill.</summary>
    public ImmutableArray<StatusPart> Parts { get; init; } = [];

    /// <summary>The middle dots between placed parts, by their left edge.</summary>
    public ImmutableArray<float> Separators { get; init; } = [];

    public int? Hovered { get; init; }

    public int? Pressed { get; init; }
}

internal static partial class StatusFormat
{
    private const string Separator = StatusVisual.Separator;

    internal static StatusVisual For( AppState state, PresentationMode mode, bool clicks, string helpBinding, UiText uiText,
        string restoreToolbar = "", string helpBindings = "", string paletteBinding = "" )
    {
        if ( state.Notices.Kind == NoticeKind.RecordingPortalPurpose )
        {
            return Styled( new( "", state.Notices.Text ), state.StatusBarOptions );
        }

        var text = uiText.Panels;
        var labels = uiText.Labels;
        if ( !state.StatusVisible )
        {
            return WithoutStatus( state, uiText );
        }

        var parts = SceneSegments( state, uiText );
        var options = state.StatusBarOptions;
        AddSelection( state, parts, uiText );
        if ( options.ShowActiveOutput && (state.OutputCount >= 2 || options.ShowActiveOutputAlways) && state.ActiveOutputName is { } output )
        {
            var segment = state.OutputMoveSupported
                ? new StatusSegment( output, StatusAction.ActiveOutput, uiText.Status.CurrentMonitorClickForNext )
                : new( output );
            parts.Insert( 0, segment );
        }

        // While the zoom pill is hidden for this run, the line leads with the zoom, as Wayscriber's status badge shows it, so that a narrow band
        // or a notice's toast leaves it in view. With the status bar off the corner badge has it, even while a notice brings the line back.
        if ( state.StatusVisible && !state.ZoomPillVisible && state.Viewport.Zoom > 1 )
        {
            parts.Insert( 0, new( ZoomPillSurface.Readout( state.Viewport.Zoom, state.Viewport.Locked, uiText.Zoom ) ) );
        }

        AddToolSegments( state, mode, parts, labels, uiText );
        AddActivity( state, parts, uiText );

        if ( state.WaitingMessages > 0 )
        {
            parts.Insert( 0, new( uiText.Decisions.Waiting( state.WaitingMessages ), StatusAction.WaitingMessages ) );
        }

        if ( options.ShowStatusContextIndicators && clicks )
        {
            parts.Add( new( uiText.Status.ClickHighlights, StatusAction.ClickHighlights, uiText.Status.ClickHighlightsClickToTurnOff ) );
        }

        // The zoom pill shows the zoom while zoomed. A hidden toolbar says how to bring it back.
        if ( options.ShowStatusToolbarHint && state.Config.Toolbar.Enabled &&
             (state.Toolbar is { Visible: false } or { Display: Config.ToolbarDisplay.Hidden }) )
        {
            parts.Add( new( text.ToolbarHidden + (restoreToolbar.Length > 0 ? Separator + restoreToolbar : ""), StatusAction.Toolbar,
                uiText.Status.ShowTheToolbarAgain ) );
        }

        if ( options.ShowStatusHelp && paletteBinding.Length > 0 )
        {
            parts.Add( new( paletteBinding + " " + text.Commands, StatusAction.Palette, uiText.Status.SearchEveryCommand ) );
        }

        if ( options.ShowStatusHelp && helpBinding.Length > 0 )
        {
            parts.Add( new( helpBinding + " " + text.Help, StatusAction.Help,
                uiText.Status.HelpTooltip + (helpBindings.Length > helpBinding.Length ? Separator + helpBindings : "") ) );
        }

        if ( options.ShowStatusAbout )
        {
            parts.Add( new( "Wayscriber " + state.ProductVersion, StatusAction.About, uiText.Status.AboutSharpMarker ) );
        }

        if ( state.Notices.Kind == NoticeKind.InstalledRelease )
        {
            var cue = string.Join( Separator, ReleaseCueCaption( uiText ), state.Notices.Text );

            return Styled( new( Join( parts ), null ) { Segments = [.. parts], ReleaseCue = cue }, options );
        }

        return Styled( new( Join( parts ), state.Notices.Text ) { Segments = [.. parts] }, options );
    }

    internal static string ReleaseCueCaption( UiText text ) => text.Commands.Entries[new( CommandIds.AppOpenWhatsNew )].Label;

    internal static StatusVisual WithoutStatus( AppState state, UiText text )
    {
        var notice = state.Notices.Kind == NoticeKind.InstalledRelease ? null : state.Notices.Text;
        if ( state.WaitingMessages == 0 )
        {
            return Styled( new( "", notice ), state.StatusBarOptions );
        }

        var waiting = text.Decisions.Waiting( state.WaitingMessages );

        return Styled( new( waiting, notice ) { Segments = [new( waiting, StatusAction.WaitingMessages )] }, state.StatusBarOptions );
    }

    /// <summary>
    /// What the line says of the page: its board, unless that is the plain live desktop; its place among its board's pages when it has company
    /// or is a picture; an image; whether the board moved; and the colours it shows in.
    /// </summary>
    private static List<StatusSegment> SceneSegments( AppState state, UiText uiText )
    {
        var parts = new List<StatusSegment>( );
        var document = state.Session.Document;
        if ( state.StatusBarOptions.ShowStatusBoard && (document.ActiveBoard.Id != BoardId.Overlay || !state.Backdrop.IsLive) )
        {
            parts.Add( new( document.BoardOf( state.Scene ).Name, StatusAction.Background, uiText.Status.BoardClickToChangeIt ) );
        }

        var (index, count) = document.PagePlace( state.Scene );
        if ( state.StatusBarOptions.ShowStatusPage && (count > 1 || state.Backdrop.Picture is not null) )
        {
            // A page still called by its position needs no name after the position.
            var position = index + 1;
            var named = state.Scene.Name != Scene.NumberedPageName( position ) && state.Scene.Name != $"Scene {position}";
            parts.Add( new( uiText.Status.PagePosition( position, count ) + (named ? Separator + state.Scene.Name : ""), StatusAction.Scenes,
                uiText.Status.PagesClickToSwitchOrAddOne ) );
        }

        // A replay's frames keep the page's backdrop, so the one named is the one shown.
        if ( state.StatusBarOptions.ShowStatusContextIndicators && state.Backdrop.Picture is not null )
        {
            parts.Add( new( uiText.Status.Image ) );
        }

        if ( state.StatusBarOptions.ShowStatusContextIndicators && state.Backdrop.Board is not null )
        {
            if ( state.Viewport.Offset != default && state.Config.Boards.ShowPanBadge )
            {
                // As Wayscriber's PANNED badge, which boards.showPanBadge turns off: Space+drag moved the board, and a click puts it back.
                parts.Add( new( uiText.Status.Moved, StatusAction.Board, uiText.Status.BoardMovedClickToPutBack ) );
            }
        }

        // The drawing shows in other colours than it has: the segment says so, and a click shows it as drawn again.
        if ( state.StatusBarOptions.ShowStatusContextIndicators && !Config.RenderProfileNames.IsBuiltIn( state.RenderProfileId ) )
        {
            parts.Add( new( state.RenderProfileLabel, StatusAction.Colors, uiText.Status.CustomColourProfileClickForNormalColours ) );
        }
        else if ( state.StatusBarOptions.ShowStatusContextIndicators && state.ColorProfile != Config.ColorProfile.Normal )
        {
            parts.Add( state.ColorProfile == Config.ColorProfile.Print
                ? new( uiText.Status.PrintColours, StatusAction.Colors, uiText.Status.PrintProfileSelectedClickForNormalColours )
                : new( uiText.Status.HighContrast, StatusAction.Colors, uiText.Status.HighContrastSelectedClickForNormalColours ) );
        }

        return parts;
    }

    /// <summary>Segments joined by separators; the dot is followed by a space.</summary>
    private static string Join( List<StatusSegment> parts )
    {
        var text = new System.Text.StringBuilder( );
        for ( var index = 0; index < parts.Count; index++ )
        {
            if ( index > 0 )
            {
                text.Append( parts[index - 1].IsDot ? " " : Separator );
            }

            text.Append( parts[index].Label );
        }

        return text.ToString( );
    }
}
