namespace SharpMarker.Interaction.Localization;

public abstract partial class ShortcutsText
{
    public abstract string AddHint { get; }

    public abstract string ChangeHint { get; }

    public abstract string AddFooter { get; }

    public abstract string Now( string keys );
}

public sealed partial class EnglishShortcutsText
{
    public override string AddHint { get; }

    public override string ChangeHint { get; }

    public override string AddFooter { get; }

    private readonly string _nowNone;

    private readonly string _now;

    public override string Now( string keys ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, keys.Length == 0 ? _nowNone : _now, keys );
}
