namespace SharpMarker.Interaction.Localization;

/// <summary>Session file actions: the name prompt and its refusals.</summary>
public abstract partial class SessionActionsText
{
    public abstract string FinishTheCurrentOperationFirst { get; }

    public abstract string SkipTourToClear { get; }

    public abstract string SessionNameEnterToConfirmEscapeToCancel { get; }

    public abstract string ValidNameHint { get; }
}
