using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ChromeCommands
{
    /// <summary>Puts every tool back to its configured defaults at once, as Wayscriber does; drawings and history stay.</summary>
    internal Outcome ResetToolDefaults( )
    {
        if ( _owner.Canvas.HasGesture || State.Operations.IsHeld( OperationHold.Overlay ) )
        {
            State.Notices.Tell( _owner.UiText.Operations.Finish );

            return Outcome.Consumed;
        }

        // Choosing Pen first runs the usual tool change: text and polygon work end, the selection clears and passthrough learns the choice.
        var result = _owner.CanvasCommands.ChooseTool( Tool.Pen );
        if ( !_owner.Publisher.Publish( SessionDefaults.ClearToolState( State.Session, State.Config ) ) )
        {
            return result.Combine( Outcome.Consumed );
        }

        State.StyleLibrary.ForgetPreset( );
        State.PenBeforeBoards = null;
        State.PreviewTools = null;
        State.StickyNoteMode = false;
        State.EraserMode = SessionDefaults.StartingEraserMode( State.Config );
        State.EraserShape = SessionDefaults.StartingEraserShape( State.Config );
        State.NextNoteColor = StickyNotes.DefaultColor;
        State.Notices.Tell( _owner.UiText.ChromeNotices.ToolDefaultsResetToConfigurationDefaultsDrawingsWerePreserved );

        return result.Combine( Outcome.Consumed );
    }

    internal Outcome OpenCaptureFolder( )
    {
        var admission = State.Operations.Admit( OperationSlot.CaptureFolder, _owner.UiText.Operations );
        if ( !admission.Accepted )
        {
            State.Notices.Tell( admission.Refusal ?? _owner.UiText.Operations.Finish );

            return Outcome.Consumed;
        }

        return Outcome.With( new OpenCaptureDirectory( admission.Id, State.Config.Capture.ScreenshotDirectory ) );
    }

    /// <summary>
    /// The tray opens a file, a folder or a page in another application. The desktop may first ask which one, so the opening holds the
    /// overlay's foreground as a companion window does, and the overlay is unmapped for it.
    /// </summary>
    internal Outcome OpenTrayLink( string link, string target ) =>
        StartOperation( OperationSlot.TrayLink, operation => new LaunchTrayLink( operation, link, target ) );

    internal Outcome OpenLogFolder( ) => _owner.HostCapabilities.LogFolder is { } folder ? OpenTrayLink( CommandNames.OpenLogFolder, folder ) : Outcome.Ignored;
}
