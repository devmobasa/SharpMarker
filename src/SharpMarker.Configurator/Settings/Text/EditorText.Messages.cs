using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public abstract partial class EditorText
{
    public abstract IReadOnlyList<string> Smoothing { get; }

    public abstract IReadOnlyList<string> Recognition { get; }

    public abstract IReadOnlyDictionary<string, string> Drags { get; }

    public abstract string AddFontLabel( string label );

    public abstract string CopyFailure( string detail );

    public abstract string SaveFailure( string detail );

    public abstract string FixToSave( string problem, int additional );

    public abstract string FontUnavailable( string key );

    public abstract string BindingConflicts( int count );

    public abstract string DocumentNote( string label, string detail );

    public abstract string Percent( double value );

    public abstract string Pixels( string value );

    public abstract string AdjacentUnit( double value, string? unit );

    public abstract string ButtonHeading( string label );

    public abstract string DragToolLabel( string button, string gesture );

    public abstract string DragColorLabel( string button, string gesture );
}

public sealed partial class EnglishEditorText : EditorText
{
    private readonly string _addFontLabel;

    private readonly string _copyFailure;

    private readonly string _saveFailure;

    private readonly string _fixOne;

    private readonly string _fixMany;

    private readonly string _fontUnavailable;

    private readonly string _oneConflict;

    private readonly string _manyConflicts;

    private readonly string _documentNote;

    private readonly string _percent;

    private readonly string _pixels;

    private readonly string _adjacentUnit;

    private readonly string _buttonHeading;

    private readonly string _dragToolLabel;

    private readonly string _dragColorLabel;

    public override IReadOnlyList<string> Smoothing { get; }

    public override IReadOnlyList<string> Recognition { get; }

    public override IReadOnlyDictionary<string, string> Drags { get; }

    public override string AddFontLabel( string label ) => string.Format( CultureInfo.InvariantCulture, _addFontLabel, label );

    public override string CopyFailure( string detail ) => string.Format( CultureInfo.InvariantCulture, _copyFailure, detail );

    public override string SaveFailure( string detail ) => string.Format( CultureInfo.InvariantCulture, _saveFailure, detail );

    public override string FixToSave( string problem, int additional ) =>
        string.Format( CultureInfo.InvariantCulture, additional == 0 ? _fixOne : _fixMany, problem, additional );

    public override string FontUnavailable( string key ) => string.Format( CultureInfo.InvariantCulture, _fontUnavailable, key );

    public override string BindingConflicts( int count ) => string.Format( CultureInfo.InvariantCulture, count == 1 ? _oneConflict : _manyConflicts, count );

    public override string DocumentNote( string label, string detail ) => string.Format( CultureInfo.InvariantCulture, _documentNote, label, detail );

    public override string Percent( double value ) => string.Format( CultureInfo.InvariantCulture, _percent, value );

    public override string Pixels( string value ) => string.Format( CultureInfo.InvariantCulture, _pixels, value );

    public override string AdjacentUnit( double value, string? unit ) => string.Format( CultureInfo.InvariantCulture, _adjacentUnit, value, unit );

    public override string ButtonHeading( string label ) => string.Format( CultureInfo.InvariantCulture, _buttonHeading, label );

    public override string DragToolLabel( string button, string gesture ) =>
        string.Format( CultureInfo.InvariantCulture, _dragToolLabel, button.ToLowerInvariant( ), gesture );

    public override string DragColorLabel( string button, string gesture ) =>
        string.Format( CultureInfo.InvariantCulture, _dragColorLabel, button.ToLowerInvariant( ), gesture );

    private static readonly string[] SmoothingCaptions = ["Off", "Minimal", "Light", "Medium", "Strong", "Stronger", "Maximum"];

    private static readonly string[] RecognitionCaptions = ["Precise", "Careful", "Balanced", "Forgiving", "Very forgiving"];

    private static readonly IReadOnlyDictionary<string, string> DragCaptions = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [DragSettingNames.DragTool] = "Plain drag",
        [DragSettingNames.ShiftDragTool] = "Shift + drag",
        [DragSettingNames.CtrlDragTool] = "Ctrl + drag",
        [DragSettingNames.CtrlShiftDragTool] = "Ctrl + Shift + drag",
        [DragSettingNames.TabDragTool] = "Tab + drag"
    };
}
