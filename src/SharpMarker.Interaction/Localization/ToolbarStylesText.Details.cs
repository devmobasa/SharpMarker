namespace SharpMarker.Interaction.Localization;

public abstract partial class ToolbarStylesText
{
    public abstract string QuickColorHint( string label, string keys );

    public abstract string SwatchHint( string color, bool fill );

    public abstract string Selection { get; }

    public abstract string NextStroke { get; }

    public abstract string NextText { get; }

    public abstract string NextRedaction { get; }

    public abstract string EraserBrush { get; }

    public abstract string NextShape { get; }

    public abstract string SliderHint( string label, string target, bool eraser );

    public abstract string ValueHint( string label );

    public abstract string ArrowHint( string caption );

    public abstract string RestartArrow( int next );

    public abstract string RestartCallout( int next );

    public abstract string VisualRedactionHint( string caption );
}

public sealed partial class EnglishToolbarStylesText
{
    private readonly string _fillSwatch;

    private readonly string _swatch;

    private readonly string _quickColorHint;

    public override string QuickColorHint( string label, string keys ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _quickColorHint, label, keys );

    public override string SwatchHint( string color, bool fill ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         fill ? _fillSwatch : _swatch, color );

    public override string Selection { get; }

    public override string NextStroke { get; }

    public override string NextText { get; }

    public override string NextRedaction { get; }

    public override string EraserBrush { get; }

    public override string NextShape { get; }

    private readonly string _sizeOf;

    private readonly string _sliderOf;

    public override string SliderHint( string label, string target, bool eraser ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, eraser ? _sizeOf : _sliderOf, label, target );

    private readonly string _valueHint;

    public override string ValueHint( string label ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _valueHint, label );

    private readonly string _arrowHint;

    public override string ArrowHint( string caption ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _arrowHint, caption );

    private readonly string _restartArrow;

    private readonly string _restartArrowUnchanged;

    public override string RestartArrow( int next ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         next > 1 ? _restartArrow : _restartArrowUnchanged, next );

    private readonly string _restartCallout;

    private readonly string _restartCalloutUnchanged;

    public override string RestartCallout( int next ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         next > 1 ? _restartCallout : _restartCalloutUnchanged, next );

    private readonly string _visualRedaction;

    public override string VisualRedactionHint( string caption ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         _visualRedaction, caption );
}
