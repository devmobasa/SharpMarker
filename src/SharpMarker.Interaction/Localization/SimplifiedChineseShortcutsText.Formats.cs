namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseShortcutsText
{
    private readonly string _changeTheShortcutFor;

    private readonly string _replacing;

    public override string ChangeTheShortcutFor( string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _changeTheShortcutFor, label );

    public override string Replacing( string display ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _replacing, display );
}
