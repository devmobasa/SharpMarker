namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChinesePopupText
{
    public override string FooterClose { get; }

    public override string FooterEscape { get; }

    public override string FooterBack { get; }

    public override string CustomizeBack { get; }

    private readonly string _closePanel;

    public override string ClosePanel( string caption ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _closePanel, caption );

    private readonly string _hiddenItems;

    public override string HiddenItems( int count ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _hiddenItems, count );

    private readonly string _onePage;

    private readonly string _manyPages;

    public override string PageCount( string name, int count ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         count == 1 ? _onePage : _manyPages, name, count );

    private readonly string _moveEarlier;

    private readonly string _moveLater;

    private readonly string _alreadyFirst;

    private readonly string _alreadyLast;

    public override string MoveHint( string label, bool earlier, bool possible )
    {
        var template = earlier ? _alreadyFirst : _alreadyLast;
        if ( possible )
        {
            template = earlier ? _moveEarlier : _moveLater;
        }

        return string.Format( System.Globalization.CultureInfo.InvariantCulture, template, label );
    }

    private readonly string _hideEverywhere;

    private readonly string _showEverywhere;

    public override string ToggleEverywhere( string label, bool shown ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, shown ? _hideEverywhere : _showEverywhere, label );

    private readonly string _shownIn;

    private readonly string _hiddenIn;

    public override string LayoutItem( string label, string layout, bool shown ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, shown ? _shownIn : _hiddenIn, label, layout );

    private readonly string _turnOff;

    private readonly string _turnOn;

    public override string ToggleSetting( string label, bool on ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         on ? _turnOff : _turnOn, label );

    private readonly string _onIn;

    private readonly string _offIn;

    public override string LayoutSetting( string label, string layout, bool on ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, on ? _onIn : _offIn, label, layout );

    public override string PreferencesTitle { get; }

    public override string ShownInLabel { get; }

    public override string DragHint { get; }

    public override IReadOnlyDictionary<SharpMarker.Config.ToolbarLayout, string> Layouts { get; }

    public override IReadOnlyDictionary<string, string> Groups { get; }
}
