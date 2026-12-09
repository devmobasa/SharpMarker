using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Tray;

namespace SharpMarker.App;

/// <summary>A newer release the update check found; the tray offers its page until a later feed answer says otherwise.</summary>
internal sealed record AvailableRelease( string Version, string Page );

/// <summary>The tray uses catalogue availability and stable board ids; stale menu clicks never retarget another board.</summary>
internal sealed class TrayMenuModel
{
    private readonly record struct Inputs(
        string Language,
        Session Session,
        AppConfig Config,
        bool Shown,
        bool Ready,
        bool Passthrough,
        bool Frozen,
        bool PassthroughSupported,
        bool PassingThrough,
        AvailableRelease? Update, string Live, ImmutableArray<RecentCapture> Recent );

    private readonly Dictionary<BoardId, int> _boardIds = [];

    internal ImmutableArray<RecentCapture> RecentScreenshots { get; set; } = [];

    internal void ReplaceRecentScreenshots( ImmutableArray<RecentCapture> captures ) =>
        RecentScreenshots = [.. captures.DistinctBy( capture => capture.Path ).Take( CaptureRecents.MenuLimit )];

    private readonly Dictionary<string, int> _screenshotIds = new( StringComparer.Ordinal );

    private int _nextScreenshotId = LocalNames.ScreenshotIdStart;

    private Inputs _inputs;

    private long? _liveAt;

    internal long? LiveRefreshAt { get; private set; }

    private string? _liveLanguage;

    private string _live = "";

    private long _liveVersion = -1;

    private Session? _liveSession;

    private bool _liveShown;

    private TraySnapshot? _snapshot;

    internal static bool Ready( InteractionController controller ) => controller is { HasGesture: false, Router.ButtonsHeld: false } &&
                                                                      !HasModalOrTextSurface( controller.State.Surfaces.Items ) &&
                                                                      !controller.State.Operations.IsHeld( OperationHold.Document | OperationHold.Overlay );

    /// <summary>Whether a modal surface or one taking text is open; an indexed walk, as this is asked after every owner step.</summary>
    private static bool HasModalOrTextSurface( IReadOnlyList<ISurface> surfaces )
    {
        for ( var index = 0; index < surfaces.Count; index++ )
        {
            if ( surfaces[index].Traits.HasFlag( SurfaceTraits.Modal ) || surfaces[index].TextInput is not null )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Capture and Help run as a compositor binding's command does, through the daemon: a hidden overlay shows first and then runs the
    /// command once. Region follows the capture preference, as Wayscriber's tray region does.
    /// </summary>
    internal static bool RunsInOverlay( string command ) => command is CommandNames.CaptureFullScreen
        or CommandNames.CaptureActiveWindow
        or DaemonCommands.CaptureRegionAlias
        or CommandNames.ToggleHelp
        or CommandNames.OpenCommandPalette;

    internal TraySnapshot Capture( InteractionController controller, bool shown, TrayText text, AvailableRelease? update = null,
        ImmutableArray<RecentCapture> recent = default )
    {
        var state = controller.State;
        var document = state.Session.Document;
        var ready = Ready( controller );
        var frozen = state.Viewport.Frozen is not null;
        RefreshLive( controller, shown, text );
        var inputs = new Inputs( controller.UiText.Language, state.Session, state.Config, shown, ready, controller.Passthrough, frozen,
            controller.PassthroughSupported, controller.PassingThrough, update, _live, recent );

        if ( _snapshot is { } cached && _inputs == inputs )
        {
            return cached;
        }

        // Passthrough shows whether input passes through now or drawing has taken it back.
        var icon = !shown ? TrayIconState.Hidden :
            controller.Passthrough ? controller.PassingThrough ? TrayIconState.Passthrough : TrayIconState.Drawing :
            frozen ? TrayIconState.Frozen : TrayIconState.Shown;

        var boards = Boards( controller, ready );
        var page = document
            .Scenes.Where( page => page.Board == document.ActiveBoard.Id )
            .ToList( );

        var number = page.FindIndex( page => page.Id == document.Active.Id ) + 1;
        var description = text.Description( icon, document.ActiveBoard.Name, number, page.Count, document.Active.Name )
            .Replace( "&", "&amp;", StringComparison.Ordinal )
            .Replace( "<", "&lt;", StringComparison.Ordinal )
            .Replace( ">", "&gt;", StringComparison.Ordinal );

        _inputs = inputs;
        _snapshot = new( icon, description, [
            new( LocalNames.LiveStateId, _live, Enabled: false ),
            .. UpdateItems( update, text, ready ),
            new( 1, shown ? text.TrayHideOverlay : text.TrayShowOverlay, new( TrayActionNames.Toggle ), ready ),
            PassthroughItem( controller, shown, ready ),
            new( 3, frozen ? text.TrayGoLive : text.TrayFreeze, new( CommandNames.ToggleFreeze ), ready &&
                                                                                     shown &&
                                                                                     controller.Availability( CommandNames.ToggleFreeze )
                                                                                         .Available ),
            new( 11, text.TrayCapture, Children: CaptureItems( controller, shown, text, ready ) ),
            RecentScreenshotsItem( recent, controller.UiText.Capture, ready ),
            InOverlay( controller, 30, CommandNames.OpenCommandPalette, text.TrayCommandPalette, shown, ready ),
            InOverlay( controller, 15, CommandNames.ToggleHelp, text.TrayHelp, shown, ready ),

            // The boards sit in the menu itself, between dividers, so one click switches; no submenu needs opening first.
            new( 2000, "", Separator: true ),
            .. boards,
            new( 2001, "", Separator: true ),
            Command( controller, 5, CommandNames.OpenConfigurator, text.TraySettings, ready ),
            Command( controller, 16, CommandNames.OpenSessionSettings, text.TraySessionSettings, ready ),
            Command( controller, 9, CommandNames.OpenInterfaceLanguage, text.TrayInterfaceLanguage, ready ),
            new( 17, text.TrayOpenConfigFile, new( TrayActionNames.OpenConfigFile ), ready ),
            new( 18, text.TrayOpenLogFolder, new( TrayActionNames.OpenLogFolder ), ready ),
            Command( controller, 19, CommandNames.CopyDebugInfo, text.TrayCopyDebugInfo, ready ),
            Command( controller, 6, CommandNames.OpenAbout, text.TrayAbout, ready ),
            Command( controller, 8, CommandNames.CheckUpdates, text.TrayCheckUpdates, ready ),
            new( 7, state.Config.Session.Save ? text.TrayQuitAndSave : text.TrayQuit, new( TrayActionNames.Stop ) )
        ] );

        return _snapshot;
    }

    private void RefreshLive( InteractionController controller, bool shown, TrayText text )
    {
        var state = controller.State;
        var history = state.Operations.History;
        var clock = state.Clock;
        if ( _liveVersion == history.Version && ReferenceEquals( _liveSession, state.Session ) && _liveShown == shown &&
             _liveLanguage == controller.UiText.Language )
        {
            LiveRefreshAt = null;

            return;
        }

        if ( _liveAt is { } last && clock.Elapsed( last, clock.Timestamp ) < TimeSpan.FromSeconds( LocalNames.LiveUpdateSeconds ) )
        {
            LiveRefreshAt = clock.After( last, TimeSpan.FromSeconds( LocalNames.LiveUpdateSeconds ) );

            return;
        }

        LiveRefreshAt = null;
        _liveLanguage = controller.UiText.Language;
        _liveAt = clock.Timestamp;
        _liveVersion = history.Version;
        _liveSession = state.Session;
        _liveShown = shown;
        for ( var index = 0; index < history.Count; index++ )
        {
            var entry = history[index];
            if ( entry.State == ActivityState.Running )
            {
                var activity = controller.UiText.Activity;
                _live = entry.Name + StatusVisual.Separator + activity.State( entry.State );
                if ( entry.Total > 0 )
                {
                    _live += StatusVisual.Separator + activity.Progress( entry.Done, entry.Total );
                }

                return;
            }
        }

        var document = state.Session.Document;
        var (page, count) = document.PagePlace( document.Active );
        _live = text.LiveState( shown, document.ActiveBoard.Name, page + 1, count );
    }

    private ImmutableArray<TrayMenuItem> Boards( InteractionController controller, bool ready )
    {
        var document = controller.State.Session.Document;

        return document
            .ListedBoards( )
            .Select( board =>
            {
                if ( !_boardIds.TryGetValue( board.Id, out var id ) )
                {
                    id = 100 + _boardIds.Count;
                    _boardIds.Add( board.Id, id );
                }

                return new TrayMenuItem( id, board.Name, new( CommandNames.SwitchBoard, board.Id ), ready &&
                                                                                                    controller.Availability( CommandNames.SwitchBoard,
                                                                                                            board.Id )
                                                                                                        .Available, board.Id == document.ActiveBoard.Id,
                    Radio: true );
            } )
            .ToImmutableArray( );
    }

    /// <summary>
    /// Passthrough is named for what choosing it does next, as the palette names it, and so carries no check. Chosen while the overlay is
    /// hidden, it shows the overlay passing input through.
    /// </summary>
    private static TrayMenuItem PassthroughItem( InteractionController controller, bool shown, bool ready )
    {
        var command = controller.Commands.Get( CommandNames.TogglePassthrough );
        var label = command.StateLabel( shown && controller.Passthrough );
        var enabled = ready && (!shown || controller.Availability( CommandNames.TogglePassthrough ) is { Available: true });

        return new( 2, label, new( CommandNames.TogglePassthrough ), enabled );
    }

    /// <summary>The update notice leads the menu, above a divider, only while the update check knows a newer release.</summary>
    private static TrayMenuItem[] UpdateItems( AvailableRelease? update, TrayText text, bool ready )
    {
        if ( update is null )
        {
            return [];
        }

        return [new( 10, text.UpdateAvailable( update.Version ), new( TrayActionNames.OpenReleasePage ), ready ), new( 2002, "", Separator: true )];
    }

    private TrayMenuItem RecentScreenshotsItem( ImmutableArray<RecentCapture> recent, CaptureText text, bool ready )
    {
        var visible = recent.IsDefault ? [] : recent.Take( CaptureRecents.MenuLimit ).ToArray( );
        foreach ( var path in _screenshotIds.Keys.ToArray( ) )
        {
            if ( !visible.Any( capture => capture.Path == path ) )
            {
                _screenshotIds.Remove( path );
            }
        }

        return new( LocalNames.RecentScreenshotsId, text.RecentScreenshots, Enabled: ready && visible.Length > 0,
            Children: [.. visible.Select( capture => ScreenshotItem( capture, text, ready ) )] );
    }

    private TrayMenuItem ScreenshotItem( RecentCapture capture, CaptureText text, bool ready )
    {
        var path = capture.Path;
        if ( !_screenshotIds.TryGetValue( path, out var id ) )
        {
            id = _nextScreenshotId;
            _nextScreenshotId -= LocalNames.IdsPerScreenshot;
            _screenshotIds.Add( path, id );
        }

        return new( id, text.RecentScreenshotLabel( Path.GetFileName( path ), capture.CapturedAt ), Enabled: ready, Children: [
            new( id - 1, text.Copy, new( TrayActionNames.CopyScreenshot, path ), ready ),
            new( id - 2, text.ShowScreenshotInFolder, new( TrayActionNames.RevealScreenshot, path ), ready )
        ] );
    }

    private static ImmutableArray<TrayMenuItem> CaptureItems( InteractionController controller, bool shown, TrayText text, bool ready ) =>
    [
        InOverlay( controller, 12, CommandNames.CaptureFullScreen, text.TrayCaptureFullScreen, shown, ready ),
        InOverlay( controller, 13, CommandNames.CaptureActiveWindow, text.TrayCaptureActiveWindow, shown, ready ),
        InOverlay( controller, 14, DaemonCommands.CaptureRegionAlias, text.TrayCaptureRegion, shown, ready )
    ];

    /// <summary>A hidden overlay shows before the command runs, so only an overlay already shown can refuse it here.</summary>
    private static TrayMenuItem InOverlay( InteractionController controller, int id, string command, string label, bool shown, bool ready )
    {
        var resolved = DaemonCommands.ResolveInDaemon( command, controller.State.Config );

        return new( id, label, new( command ), ready &&
                                               (!shown ||
                                                controller.Availability( resolved )
                                                    .Available) );
    }

    private static TrayMenuItem Command( InteractionController controller, int id, string command, string label, bool ready )
    {
        var definition = controller.Commands.Get( command );

        return new( id, label, new( definition.Name ), ready &&
                                                       controller.Availability( definition.Name )
                                                           .Available );
    }
}

file static class LocalNames
{
    internal const int LiveStateId = 2003;

    internal const int RecentScreenshotsId = 31;

    internal const int ScreenshotIdStart = int.MaxValue;

    internal const int IdsPerScreenshot = 3;

    internal const int LiveUpdateSeconds = 1;
}
