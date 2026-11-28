namespace SharpMarker.Interaction.Localization;

public abstract partial class ContextMenuText
{
    public abstract string Footer { get; }

    public abstract string Selected( int count );
}

public sealed partial class EnglishContextMenuText
{
    public override string Footer { get; }

    private readonly string _selected;

    public override string Selected( int count ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _selected, count );
}
