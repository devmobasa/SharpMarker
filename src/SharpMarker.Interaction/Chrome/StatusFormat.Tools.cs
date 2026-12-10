using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Chrome;

internal static partial class StatusFormat
{
    internal static string ToolName( AppState state, Tool tool, UiText text ) =>
        state.StickyNoteArmed ? text.Status.StickyNote : UiLabels.ToolName( tool, text.Labels, state.EraserMode );

    private static void AddToolSegments( AppState state, PresentationMode mode, List<StatusSegment> parts, LabelText labels, UiText uiText )
    {
        var options = state.StatusBarOptions;
        var tools = state.PreviewTools ?? state.Session.Tools;
        var tool = ToolName( state, tools.CurrentTool, uiText );
        var colored = mode == PresentationMode.None && !state.StickyNoteArmed && tools.CurrentTool is not (Tool.Select or Tool.Eraser or Tool.Redaction);
        if ( options.ShowStatusColor )
        {
            var dot = new StatusSegment( StatusSegment.DotLabel ) { IsDot = true };
            if ( colored )
            {
                dot = new( StatusSegment.DotLabel, StatusAction.Color, uiText.Status.ColorClickToPickAnother )
                {
                    IsDot = true,
                    Color = tools.StyleFor( tools.CurrentTool ).Stroke
                };
            }

            parts.Add( dot );
        }

        if ( options.ShowStatusTool )
        {
            parts.Add( mode == PresentationMode.None
                ? new( tool, StatusAction.Tools, uiText.Status.ToolClickToChooseAnother )
                : new( UiLabels.PresentationName( mode, labels ) ) );
        }

        // While presenting there is no size to show; the spotlight's magnification takes its place.
        if ( options.ShowStatusSize && mode == PresentationMode.Spotlight )
        {
            var unavailable = !state.CanMagnifySpotlight && state.SpotlightMagnification > 1;
            var readout = uiText.Status.Magnification( state.SpotlightMagnification, unavailable );
            parts.Add( new( readout, StatusAction.SpotlightMagnification, uiText.Status.SpotlightMagnificationScrollOrToolbar ) );
        }

        var sized = tools.CurrentTool is not (Tool.Select or Tool.Eraser) || tools.CurrentTool == Tool.Eraser && state.EraserMode == EraserMode.Pixel;
        if ( options.ShowStatusSize && mode == PresentationMode.None && sized )
        {
            parts.Add( tools.CurrentTool switch
            {
                Tool.Text => new( uiText.Status.Pixels( tools.Text.Size ), StatusAction.Style, uiText.Status.TextSizeClickToAdjust ),
                Tool.Redaction => new( uiText.Status.Strength( tools.Redaction.Strength ), StatusAction.Style,
                    uiText.Status.StrengthClickToAdjust ),
                _ => new( uiText.Status.Pixels( tools.StyleFor( tools.CurrentTool ).Width ), StatusAction.Style,
                     uiText.Status.SizeClickToAdjust )
            } );
        }
    }
}
