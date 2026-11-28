namespace SharpMarker.Interaction.Localization;

public abstract partial class ShortcutsText
{
    public abstract string ChangeTheShortcutFor( string label );

    public abstract string Replacing( string display );
}

public sealed partial class EnglishShortcutsText
{
    private readonly string _changeTheShortcutFor;

    private readonly string _replacing;

    public override string ChangeTheShortcutFor( string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _changeTheShortcutFor, label );

    public override string Replacing( string display ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _replacing, display );
}
