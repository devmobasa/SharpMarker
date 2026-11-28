namespace SharpMarker.Interaction.Localization;

public abstract partial class ToolbarText
{
    public abstract string RestoreToolbar( string value );

    public abstract string ShapesFace( string shape );

    public abstract string DragHideDisplayKeyboard( string hide, string display, string keyboard );
}

public sealed partial class EnglishToolbarText
{
    private readonly string _restoreToolbar;

    private readonly string _shapesFace;

    private readonly string _dragHideDisplayKeyboard;

    public override string RestoreToolbar( string value ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _restoreToolbar, value );

    public override string ShapesFace( string shape ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _shapesFace, shape );

    public override string DragHideDisplayKeyboard( string hide, string display, string keyboard ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _dragHideDisplayKeyboard, hide, display, keyboard );
}
