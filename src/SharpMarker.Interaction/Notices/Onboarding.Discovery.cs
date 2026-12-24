using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Notices;

internal sealed partial class Onboarding
{
    private static readonly (DiscoveryTip Tip, int Sessions)[] DiscoverySchedule =
    [
        (DiscoveryTip.Help, 2), (DiscoveryTip.CommandPalette, 3), (DiscoveryTip.QuickAccess, 2),
        (DiscoveryTip.StatusBar, 3), (DiscoveryTip.CanvasPopover, 5), (DiscoveryTip.ZoomChip, 7)
    ];

    private readonly HashSet<DiscoveryTip> _shownThisShowing = [];

    private readonly HashSet<DiscoveryTip> _usedBeforeLoad = [];

    private bool _showing = true;

    private bool _sessionStarted;

    private bool HasTip => HasSurface<ShortcutTipSurface>( );

    private bool Quiet => !owner.TouchInput.Recognizing && !owner.Router.ButtonsHeld && !owner.Canvas.HasGesture && !Typing;

    private bool Typing
    {
        get
        {
            foreach ( var surface in State.Surfaces.Items )
            {
                if ( surface.TextInput is not null )
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal void BeginShowing( )
    {
        _showing = true;
        if ( !Arrived || _sessionStarted || _saved.Unavailable )
        {
            return;
        }

        _sessionStarted = true;
        ForgetShownTips( );
        var progress = _saved.Discovery;
        _saved = _saved with { Discovery = progress with { Sessions = Math.Min( DiscoveryLimits.SessionMaximum, progress.Sessions + 1 ) } };
        foreach ( var tip in _usedBeforeLoad )
        {
            Learn( tip );
        }

        _usedBeforeLoad.Clear( );
        _dirty = true;
    }

    /// <summary>Every tip may show again in a new showing, except one that the hidden overlay kept and that goes on showing now.</summary>
    private void ForgetShownTips( )
    {
        _shownThisShowing.Clear( );
        if ( State.Surfaces.Find<ShortcutTipSurface>( ) is { Discovery: { } kept } )
        {
            _shownThisShowing.Add( kept );
        }
    }

    internal void EndShowing( )
    {
        _showing = false;
        _sessionStarted = false;
        SetAutomaticTourDeferred( false );
        SetReleaseNotice( null );
        if ( State.Notices.Kind == NoticeKind.InstalledRelease )
        {
            State.Notices.Clear( );
        }
    }

    private bool HasSurface<T>( ) where T : ISurface
    {
        foreach ( var surface in State.Surfaces.Items )
        {
            if ( surface is T )
            {
                return true;
            }
        }

        return false;
    }

    private void SettleDiscovery( )
    {
        if ( !Arrived || _saved.Unavailable || !Hints || Touring || owner.Publisher.Question is not null || !TipShown || !Quiet || HasTip ||
             State.Notices.Kind == NoticeKind.InstalledRelease || HasSurface<NoticeToastSurface>( ) )
        {
            return;
        }

        if ( IsToolbarHidden && CanDiscover( DiscoveryTip.ToolbarHidden, DiscoveryLimits.ToolbarReminderMaximum ) )
        {
            ShowDiscovery( DiscoveryTip.ToolbarHidden );

            return;
        }

        if ( _saved.Tour == TourProgress.Pending )
        {
            return;
        }

        if ( _fingerStroke && State.Config.Touch.Gestures == true && CanDiscover( DiscoveryTip.TouchGestures, DiscoveryLimits.TouchTipMaximum ) )
        {
            ShowDiscovery( DiscoveryTip.TouchGestures );

            return;
        }

        foreach ( var (tip, sessions) in DiscoverySchedule )
        {
            if ( _saved.Discovery.Sessions >= sessions && CanDiscover( tip, DiscoveryLimits.RepeatMaximum ) && IsRelevant( tip ) )
            {
                ShowDiscovery( tip );

                return;
            }
        }
    }

    private bool CanDiscover( DiscoveryTip tip, int maximum ) => !_shownThisShowing.Contains( tip ) &&
        !_saved.Discovery.Learned.Contains( tip ) && _saved.Discovery.Counts.GetValueOrDefault( tip ) < maximum;

    private bool IsToolbarHidden => State.Config.Toolbar.Enabled && (!State.Toolbar.Visible || State.Toolbar.Display == ToolbarDisplay.Hidden);

    private bool IsRelevant( DiscoveryTip tip ) => tip switch
    {
        DiscoveryTip.StatusBar => IsBoardStatusShown( ),
        DiscoveryTip.CanvasPopover => IsCanvasPopoverShown( ),
        DiscoveryTip.ZoomChip => IsZoomShown( ),
        _ => true
    };

    private bool IsBoardStatusShown( )
    {
        foreach ( var surface in State.Surfaces.Items )
        {
            if ( surface is StatusBarSurface status )
            {
                return status.Shows( StatusAction.Background ) || status.Shows( StatusAction.Scenes );
            }
        }

        return false;
    }

    private bool IsCanvasPopoverShown( )
    {
        owner.Toolbar.Refresh( );

        return owner.Toolbar.Shows( WidgetIds.Overflow );
    }

    private bool IsZoomShown( )
    {
        foreach ( var surface in State.Surfaces.Items )
        {
            if ( surface is ZoomPillSurface zoom )
            {
                return zoom.HasControls;
            }
        }

        return false;
    }

    private void ShowDiscovery( DiscoveryTip tip )
    {
        var progress = _saved.Discovery;
        var counts = progress.Counts.SetItem( tip, progress.Counts.GetValueOrDefault( tip ) + 1 );
        _saved = _saved with { Discovery = progress with { Counts = counts } };
        _shownThisShowing.Add( tip );
        _dirty = true;
        State.Surfaces.Push( new ShortcutTipSurface( this, discovery: tip ) );
    }

    internal void Learn( DiscoveryTip tip )
    {
        if ( tip == DiscoveryTip.TouchGestures )
        {
            DismissTouchTip( );
        }

        if ( !Arrived )
        {
            _usedBeforeLoad.Add( tip );

            return;
        }

        var progress = _saved.Discovery;
        if ( !progress.Learned.Contains( tip ) )
        {
            _saved = _saved with { Discovery = progress with { Learned = progress.Learned.Add( tip ) } };
            _dirty = true;
        }
    }

    internal void AcknowledgeDiscovery( DiscoveryTip tip )
    {
        Learn( tip );
        CloseTip( );
    }

    private void LearnSurface( SurfaceId id )
    {
        if ( id == BoardsPanelSurface.SurfaceId )
        {
            Learn( DiscoveryTip.StatusBar );
        }
        else if ( id.Value == SurfaceNames.Help )
        {
            Learn( DiscoveryTip.Help );
        }
        else if ( id.Value == SurfaceNames.Palette )
        {
            Learn( DiscoveryTip.CommandPalette );
        }
        else if ( id.Value is SurfaceNames.Menu or SurfaceNames.Properties || id == RadialMenuSurface.SurfaceId )
        {
            Learn( DiscoveryTip.QuickAccess );
        }
    }

    private void LearnCommand( CommandDef command )
    {
        if ( command.Name is CommandNames.ZoomIn or CommandNames.ZoomOut or CommandNames.ResetZoom )
        {
            Learn( DiscoveryTip.ZoomChip );
        }

        if ( command.Specification.CategoryId is CommandGroups.Boards or CommandGroups.Pages )
        {
            Learn( DiscoveryTip.StatusBar );
        }
    }

    internal string DiscoveryMessage( DiscoveryTip tip )
    {
        if ( tip == DiscoveryTip.TouchGestures )
        {
            return UiText.Tour.TouchGestures( State.Config.Touch.TwoFingerTapUndo );
        }

        return string.Format( CultureInfo.InvariantCulture, UiText.Tour.DiscoveryMessages[tip], DiscoveryKey( tip ) );
    }

    private string DiscoveryKey( DiscoveryTip tip )
    {
        if ( tip == DiscoveryTip.QuickAccess )
        {
            return QuickAccessKeys( );
        }

        var command = tip switch
        {
            DiscoveryTip.Help => CommandNames.ToggleHelp,
            DiscoveryTip.CommandPalette => CommandNames.OpenCommandPalette,
            DiscoveryTip.ZoomChip => CommandNames.ZoomIn,
            _ => CommandNames.ToggleToolbar
        };

        return Key( command ) ?? Commands.Get( command ).Label;
    }

    private string QuickAccessKeys( )
    {
        var context = Key( CommandNames.OpenSelectionProperties );
        var radial = Key( CommandNames.ToggleRadialMenu );
        if ( context is null )
        {
            return radial ?? Commands.Get( CommandNames.ToggleRadialMenu ).Label;
        }

        return radial is null ? context : context + " / " + radial;
    }

    private bool _fingerStroke;

    /// <summary>Only a published finger stroke can offer the touch tip; canceled previews and mouse or pen strokes cannot.</summary>
    internal void NoteFingerStroke( )
    {
        if ( State.Config.Touch.Gestures == true )
        {
            _fingerStroke = true;
        }
    }

    private void DismissTouchTip( )
    {
        foreach ( var surface in State.Surfaces.Items )
        {
            if ( surface is ShortcutTipSurface { Discovery: SharpMarker.Config.DiscoveryTip.TouchGestures } )
            {
                CloseTip( );

                return;
            }
        }
    }
}
