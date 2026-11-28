namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseShortcutsText
{
    public override string AddHint { get; }

    public override string ChangeHint { get; }

    public override string AddFooter { get; }

    private readonly string _nowNone;

    private readonly string _now;

    public override string Now( string keys ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, keys.Length == 0 ? _nowNone : _now, keys );
}
