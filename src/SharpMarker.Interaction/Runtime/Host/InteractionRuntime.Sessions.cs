using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    private Outcome CompleteSessionFile( OperationCompletion<SessionFileResolved> completion, OperationId operation )
    {
        if ( !completion.TryGetValue( out var resolved ) )
        {
            return Fallback( OperationSlot.SessionFile, completion );
        }

        State.Surfaces.Remove( OperationSpecs.For( OperationSlot.SessionFile )
            .Surface );

        var result = resolved.Adopt && resolved.Session is not null ? Onboarding.LeavePracticeForSessionAdoption( ) : Outcome.Consumed;
        if ( resolved is { Adopt: true, Session: { } session } )
        {
            var replaced = !ReferenceEquals( State.Session.Document, session.Document );
            if ( replaced )
            {
                var tools = TemporaryEraser.PersistenceSnapshot.Tools;
                TemporaryEraser.EndChoice( );
                result = result.Combine( Scenes.FinishForSceneChange( ) );
                SettleView( );
                State.Viewport = State.Viewport.Reset( );
                State.PenBeforeBoards = resolved.Created ? SessionDefaults.FirstPenBeforeBoards( session, State.Config ) : null;
                if ( resolved.Created )
                {
                    State.EraserMode = SessionDefaults.StartingEraserMode( State.Config );
                    State.EraserShape = SessionDefaults.StartingEraserShape( State.Config );
                }

                session = KeepToolsUnlessRestored( session, resolved.Created, tools );
            }
            else
            {
                session = TemporaryEraser.ForRuntime( session );
            }

            // Opening restores the whole document; only new content applies the shape admission limit.
            if ( !Publisher.Publish( session ) )
            {
                State.Notices.Tell( UiText.RuntimeNotices.TheOpenedSessionWasInvalid );

                return result;
            }

            Decisions.ObserveSessionLimits( start: true );

            if ( replaced )
            {
                State.PreviousBoard = null;
            }

            State.Surfaces.Remove( new( SurfaceNames.Sessions ) );
            State.Surfaces.Remove( BoardsPanelSurface.SurfaceId );
            result = result.Combine( Outcome.With( new SessionFileAccepted( operation ) ) );
            if ( replaced )
            {
                result = result.Combine( Scenes.RefreshForScene( ) );
            }
        }

        if ( resolved is { Adopt: true, Session: null } or { Adopt: false, Success: true } )
        {
            result = result.Combine( Outcome.With( new SessionFileAccepted( operation ) ) );
        }

        Results.Session( resolved );
        if ( resolved.Adopt && Styles.Fonts is { } fonts )
        {
            Styles.ConfigureFonts( fonts );
        }

        return result;
    }

    /// <summary>
    /// With <c>session.restoreToolState</c> off, an opened session's saved pen, colours and other tool choices are ignored and the tools
    /// in use carry on, as Wayscriber leaves them when it applies a session without its tool state. A temporary eraser hold ends on its
    /// underlying tool. A new session keeps the configured tools it was made with.
    /// </summary>
    private Session KeepToolsUnlessRestored( Session opened, bool created, ToolSettings tools )
    {
        if ( created || State.Config.Session.RestoreToolState )
        {
            return opened;
        }

        return opened with { Tools = tools, RecentColors = State.Session.RecentColors };
    }
}
