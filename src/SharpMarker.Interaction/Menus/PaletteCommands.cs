using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Menus;

/// <summary>
/// The palette's own commands: what a row hands its command (a board, a page, a template, a stamp, a colour, a preset, a profile, a theme,
/// a layout, a position, a landing, a language, a font or a session), the step a palette command opens when it has no value, and the
/// palette's switches. The command layer runs them before anything else a command does. They change the state and reach the runtime only to
/// run a command, apply a configuration and remember an overlay choice.
/// </summary>
internal sealed class PaletteCommands(
    AppState state,
    ICommandRunner runtime,
    ChromeCommands chrome,
    StyleCommands styles,
    SceneCommands scenes,
    Onboarding onboarding,
    SessionPanelContext sessions )
{
    private UiText UiText => runtime.UiText;

    private int SelectionCount => state.Selection.Length;

    /// <summary>Runs a palette command; none for a command that is not the palette's, which the command layer then runs itself.</summary>
    internal Outcome? Run( string command, object? value )
    {
        // Interface language continues only inside the palette: the tray and a shortcut open its setting, as nothing there can show the rows.
        if ( value is null && StepKind( command ) is not null && command != CommandNames.OpenInterfaceLanguage )
        {
            if ( command == PaletteCommandNames.UseSeveralMonitors && runtime.Availability( command ) is { Available: false } refusal )
            {
                state.Notices.Tell( refusal.Text! );

                return Outcome.Consumed;
            }

            return chrome.OpenPaletteStep( command );
        }

        return (command, value) switch
        {
            (PaletteCommandNames.Board, BoardId board ) => runtime.Execute( CommandNames.SwitchBoard, board ),
            (PaletteCommandNames.Template, Board template ) => runtime.Execute( CommandNames.NewBoard, template ),
            (PaletteCommandNames.Stamp, StampGlyph glyph ) => styles.ChooseStampGlyph( glyph ),
            (PaletteCommandNames.Colour, Rgba color ) => ApplyPaletteColour( color ),
            (PaletteCommandNames.Page, SceneId page ) => SwitchPalettePage( page ),
            (PaletteCommandNames.Preset, ToolPreset preset ) => ApplyPalettePreset( preset ),
            (PaletteCommandNames.Profile, string profile ) => CommitProfile( profile ),
            (PaletteCommandNames.Theme, UiTheme theme ) => SavePaletteConfig( state.Config with { Ui = state.Config.Ui with { Theme = theme } } ),
            (PaletteCommandNames.Layout, ToolbarLayout layout ) => runtime.Execute( PaletteSource.LayoutCommand( layout ) ),
            (PaletteCommandNames.ZoomPosition, BadgePosition position ) => CommitZoomPosition( position ),
            (PaletteCommandNames.StatusPosition, BadgePosition position ) => CommitStatusPosition( position ),
            (PaletteCommandNames.HudPosition, InputHudPosition position ) => chrome.PlaceInputHud( position, announce: true ),
            (PaletteCommandNames.LandingStyle, PaletteLandingStyle style ) => ChoosePaletteLanding( style ),
            (PaletteCommandNames.LandingStyle, _ ) => ChoosePaletteLanding( null ),
            (CommandNames.OpenInterfaceLanguage, string language ) => ChoosePaletteLanguage( language ),
            (PaletteCommandNames.UseSeveralMonitors, bool across ) => ChooseDrawingArea( across ),
            (PaletteCommandNames.MultiMonitor or PaletteCommandNames.PagePerMonitor, _ ) => ToggleMonitor( command ),
            (PaletteCommandNames.Motion, _ ) => TogglePaletteMotion( ),
            (PaletteCommandNames.Landing, _ ) => TogglePaletteLanding( ),
            (PaletteCommandNames.Notices, _ ) => TogglePaletteNotices( ),
            (PaletteCommandNames.TextWeight, int weight ) => runtime.Execute( CommandNames.SetTextWeight, weight ),
            (PaletteCommandNames.Font, string family ) => runtime.Execute( CommandNames.SetFontFamily, family ),
            (PaletteCommandNames.Session, SessionFileRequestChoice request ) => sessions.Request( request.Action, request.Target ),
            (PaletteCommandNames.Session, string token ) => sessions.Request( SessionFileAction.Open, token ),
            _ => null
        };
    }

    private Outcome SwitchPalettePage( SceneId page )
    {
        onboarding.Learn( DiscoveryTip.StatusBar );

        return scenes.SwitchScene( page );
    }

    /// <summary>The command opens a step of the palette instead of running at once.</summary>
    internal static bool IsStep( string name ) =>
        StepKind( name ) is not null || name is CommandNames.RenameBoard or CommandNames.RenameScene or CommandNames.InspectShortcut;

    internal static PaletteKind? StepKind( string command ) => command switch
    {
        PaletteCommandNames.Board => PaletteKind.Boards,
        PaletteCommandNames.Page => PaletteKind.Pages,
        PaletteCommandNames.Preset => PaletteKind.Presets,
        PaletteCommandNames.Stamp => PaletteKind.Stamps,
        PaletteCommandNames.Colour => PaletteKind.Colours,
        PaletteCommandNames.Font => PaletteKind.Fonts,
        PaletteCommandNames.TextWeight => PaletteKind.TextWeights,
        PaletteCommandNames.Profile => PaletteKind.Profiles,
        PaletteCommandNames.Theme => PaletteKind.Themes,
        PaletteCommandNames.Template => PaletteKind.Templates,
        PaletteCommandNames.Session => PaletteKind.Sessions,
        PaletteCommandNames.Layout => PaletteKind.Layouts,
        PaletteCommandNames.ZoomPosition => PaletteKind.ZoomPositions,
        PaletteCommandNames.StatusPosition => PaletteKind.StatusPositions,
        PaletteCommandNames.HudPosition => PaletteKind.HudPositions,
        PaletteCommandNames.LandingStyle => PaletteKind.Landings,
        PaletteCommandNames.UseSeveralMonitors => PaletteKind.DrawingAreas,
        CommandNames.OpenInterfaceLanguage => PaletteKind.Languages,
        _ => null
    };

    private Outcome ApplyPaletteColour( Rgba color )
    {
        var command = SelectionCount > 0 ? CommandNames.SetSelectionStrokeColor : CommandNames.SetDrawingColor;

        return runtime.Execute( command, color );
    }

    private Outcome ApplyPalettePreset( ToolPreset preset )
    {
        if ( SelectionCount > 0 )
        {
            return runtime.Execute( CommandNames.ApplyStylePreset, preset );
        }

        if ( state.StyleLibrary.ChosenPreset == preset.Id )
        {
            return Outcome.Consumed;
        }

        return runtime.Execute( CommandNames.ChooseStylePreset, preset.Id );
    }

    private Outcome CommitProfile( string profile )
    {
        if ( !state.Config.RenderProfiles.Contains( profile ) )
        {
            return Outcome.Consumed;
        }

        state.RenderProfileId = profile;
        state.Notices.Tell( ProfileNotice( ) );

        return Outcome.Consumed;
    }

    /// <summary>What choosing a profile says, as the profile commands do: that the canvas preview is off, normal colours, or its name.</summary>
    private string ProfileNotice( )
    {
        var text = UiText.ChromeNotices;
        if ( !state.Config.RenderProfiles.ApplyToCanvas )
        {
            return text.ColourProfileSelectedCanvasPreviewOff;
        }

        return state.RenderProfileId == RenderProfileNames.Normal ? text.NormalColours : text.RenderProfile( state.RenderProfileLabel );
    }

    private Outcome CommitZoomPosition( BadgePosition position )
    {
        state.StatusBarOptions = state.StatusBarOptions with { ZoomPillPosition = position };

        return runtime.RememberOverlay( OverlayPreference.ZoomPosition, position );
    }

    private Outcome CommitStatusPosition( BadgePosition position )
    {
        state.StatusBarOptions = state.StatusBarOptions with { StatusBarPosition = position };

        return runtime.RememberOverlay( OverlayPreference.StatusPosition, position );
    }

    /// <summary>Saves the same settings as Settings; arrangement construction still waits for the next showing.</summary>
    private Outcome ChooseDrawingArea( bool across )
    {
        var config = state.Config;
        if ( config.Overlay.UseSeveralMonitors == across )
        {
            return Outcome.Consumed;
        }

        var result = SavePaletteConfig( config with { Overlay = config.Overlay with { UseSeveralMonitors = across } } );
        state.Notices.Tell( UiText.CommandPanel.MonitorSwitches[SeveralMonitorsNoticeKey( across )] );

        return result;
    }

    private Outcome ToggleMonitor( string command )
    {
        var config = state.Config;
        var overlay = config.Overlay;

        var chosen = command switch
        {
            PaletteCommandNames.MultiMonitor => overlay with { MultiMonitor = !overlay.MultiMonitor },
            _ => overlay with { PagePerMonitor = !overlay.PagePerMonitor }
        };

        var notice = MonitorNotice( command, chosen );
        if ( command == PaletteCommandNames.PagePerMonitor && !chosen.UseSeveralMonitors )
        {
            notice += UiText.CommandPanel.MonitorSwitches[MonitorSwitchTextKey.PagePerMonitorPrerequisite];
        }

        var outcome = SavePaletteConfig( config with { Overlay = chosen } );
        state.Notices.Tell( notice );

        return outcome;
    }

    private string MonitorNotice( string command, PresentationConfig chosen )
    {
        var text = UiText.CommandPanel.MonitorSwitches;

        var key = command switch
        {
            PaletteCommandNames.MultiMonitor => chosen.MultiMonitor ? MonitorSwitchTextKey.MultiMonitorOn : MonitorSwitchTextKey.MultiMonitorOff,
            _ => chosen.PagePerMonitor ? MonitorSwitchTextKey.PagePerMonitorOn : MonitorSwitchTextKey.PagePerMonitorOff
        };

        return text[key];
    }

    private static MonitorSwitchTextKey SeveralMonitorsNoticeKey( bool enabled )
    {
        if ( enabled )
        {
            return MonitorSwitchTextKey.SeveralMonitorsOnNextShow;
        }

        return MonitorSwitchTextKey.SeveralMonitorsOffNextShow;
    }

    private Outcome TogglePaletteMotion( )
    {
        var config = state.Config;
        var motion = config.Ui.MotionReduced ? ReducedMotion.Off : ReducedMotion.On;

        return SavePaletteConfig( config with { Ui = config.Ui with { ReducedMotion = motion } } );
    }

    /// <summary>Chooses how the palette lands, or with no style that it does not.</summary>
    private Outcome ChoosePaletteLanding( PaletteLandingStyle? style )
    {
        var config = state.Config;
        var overlay = config.Overlay;

        var chosen = overlay with { AnimatePalette = style is not null, PaletteLanding = style ?? overlay.PaletteLanding };

        return SavePaletteConfig( config with { Overlay = chosen } );
    }

    /// <summary>Applies a language at once: the overlay's own save reads back as unchanged, so no reload would bring the new text.</summary>
    private Outcome ChoosePaletteLanguage( string language )
    {
        var config = state.Config;
        if ( language == config.Ui.Language )
        {
            return Outcome.Consumed;
        }

        var chosen = config with { Ui = config.Ui with { Language = language } };

        return SavePaletteConfig( chosen ).Combine( Outcome.With( new ChangeInterfaceLanguage( chosen ) ) );
    }

    private Outcome TogglePaletteLanding( )
    {
        var config = state.Config;

        return SavePaletteConfig( config with { Overlay = config.Overlay with { AnimatePalette = !config.Overlay.AnimatePalette } } );
    }

    private Outcome TogglePaletteNotices( )
    {
        var config = state.Config;
        var duration = config.Overlay.PaletteNoticeMs == PaletteNoticeLimits.Off ? PaletteNoticeLimits.MinimumMs : PaletteNoticeLimits.Off;

        return SavePaletteConfig( config with { Overlay = config.Overlay with { PaletteNoticeMs = duration } } );
    }

    /// <summary>Keeps a new size for the palette, without closing it or reloading anything, as the keys may go on changing it.</summary>
    internal Outcome Resize( float scale )
    {
        var config = state.Config;
        state.Config = config with { Overlay = config.Overlay with { PaletteScale = scale } };
        state.Notices.Tell( UiText.RuntimeNotices.PaletteSize( SizeSteps.Percent( scale ) ) );

        return Outcome.With( new SaveConfiguration( state.Config ) );
    }

    /// <summary>Shows a palette row's setting in Settings.</summary>
    internal Outcome ShowSetting( ConfiguratorFieldTarget field ) => chrome.OpenConfigurator( field.Section, field );

    /// <summary>Shows what a palette row would do, or nothing.</summary>
    internal void Preview( PalettePreview? preview )
    {
        styles.Formatting.Preview( preview?.TextProperty );
        state.PalettePreview = preview;
    }

    private Outcome SavePaletteConfig( AppConfig config )
    {
        return runtime.ApplyConfiguration( config ).Combine( Outcome.With( new SaveConfiguration( config ) ) );
    }
}

internal sealed record SessionFileRequestChoice( SessionFileAction Action, string Target );
