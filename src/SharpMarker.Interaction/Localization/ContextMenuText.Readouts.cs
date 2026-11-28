namespace SharpMarker.Interaction.Localization;

public abstract partial class ContextMenuText
{
    public abstract string SelectionDetail( string tool, int count );
}

public sealed partial class EnglishContextMenuText
{
    private readonly string _selectionDetail;

    public override string SelectionDetail( string tool, int count ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         _selectionDetail, tool, count );
}
