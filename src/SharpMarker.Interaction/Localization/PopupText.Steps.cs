using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public abstract partial class PopupText
{
    public abstract string StepUndoRedo { get; }

    public abstract string StepButtons { get; }

    public abstract string DelaySlider { get; }

    public abstract string Pace { get; }

    public abstract string AdjustSteps( string command, bool increase );
}

public sealed partial class EnglishPopupText
{
    public override string StepUndoRedo { get; }

    public override string StepButtons { get; }

    public override string DelaySlider { get; }

    public override string Pace { get; }

    private readonly string _increaseSteps;

    private readonly string _decreaseSteps;

    public override string AdjustSteps( string command, bool increase ) =>
        string.Format( CultureInfo.InvariantCulture, increase ? _increaseSteps : _decreaseSteps, command );
}

public sealed partial class SimplifiedChinesePopupText
{
    public override string StepUndoRedo { get; }

    public override string StepButtons { get; }

    public override string DelaySlider { get; }

    public override string Pace { get; }

    private readonly string _increaseSteps;

    private readonly string _decreaseSteps;

    public override string AdjustSteps( string command, bool increase ) =>
        string.Format( CultureInfo.InvariantCulture, increase ? _increaseSteps : _decreaseSteps, command );
}
