using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;
namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    internal Outcome ApplyInterfaceLanguage( UiText text )
    {
        var canceled = Router.CancelCapture( LocalNames.LanguageChanged ).Combine( ApplyUiText( text ) );
        Styles.Active?.Cancel( );
        Commands = new( State.Config, UiText.Commands, UiText.Drag, _chordGroups );

        return SettleAfterChange( canceled, flushHighlightSave: false );
    }

    /// <summary>
    /// Capture has already been cancelled by the reload owner. Surfaces that captured text at construction close through the same focus loss
    /// that dismisses them otherwise, so an unconfirmed picker edit is cancelled and its cleanup effects are returned; any still open is removed.
    /// The region picker closes through its owner instead, which also ends the freeze it holds.
    /// </summary>
    private Outcome ApplyUiText( UiText text )
    {
        if ( ReferenceEquals( text, UiText ) )
        {
            return Outcome.Ignored;
        }

        UiText = text;
        Decisions.RefreshInterfaceFontCondition( );

        return LanguageSurfaces.Retext( State, RegionPicking, CancelLanguageSample( ), text, Onboarding.Progress?.LastNotifiedRelease );
    }

    private Outcome CancelLanguageSample( )
    {
        if ( !State.Surfaces.Contains( new( SurfaceNames.Eyedropper ) ) )
        {
            return Outcome.Ignored;
        }

        // Retire the identity before picker cleanup. It may have no worker yet, and late samples must be stale immediately.
        var canceled = State.Operations.Cancel( OperationSlot.ColorSample );

        return new( true, [.. canceled.Select( id => new CancelOperation( id ) ), new SetCursor( LocalNames.DefaultCursor )] );
    }
}

file static class LanguageSurfaces
{
    internal static Outcome Retext( AppState state, RegionPicking regionPicking, Outcome result, UiText text, string? release )
    {
        if ( state.Notices.Kind == NoticeKind.InstalledRelease && release is not null )
        {
            state.Notices.Restore( (text.AppNotices.InstalledRelease( release ), NoticeKind.InstalledRelease, state.Notices.Deadline) );
        }

        foreach ( var surface in state.Surfaces.Items.ToArray( ) )
        {
            if ( surface is RegionPickerSurface )
            {
                // Its owner closes it: the freeze it waits for or caused ends and the cursor resets, so a reopened picker asks afresh.
                result = result.Combine( regionPicking.End( "" ) );

                continue;
            }

            if ( surface is ContextMenuSurface or RadialMenuSurface or ToolbarPopupSurface or ColorPickerSurface or PropertiesSurface or
                 BoardEditorSurface or BoardsPanelSurface or BoardPeekSurface or FontPickerSurface or PenFeelSurface or ShortcutCaptureSurface or
                 PromptSurface or SessionPanelSurface or EyedropperSurface or MeasureSurface )
            {
                result = result.Combine( surface.Handle( new InteractionCanceled( state.Clock.Timestamp, LocalNames.LanguageChanged ) ) );
                if ( state.Surfaces.Items.Contains( surface ) )
                {
                    result = result.Combine( surface.Handle( new FocusChanged( state.Clock.Timestamp, true, true, false ) ) );
                }

                state.Surfaces.Remove( surface.Id );
            }
        }

        return result;
    }
}

file static class LocalNames
{
    internal const string DefaultCursor = "default";

    internal const string LanguageChanged = "interface-language-changed";
}
