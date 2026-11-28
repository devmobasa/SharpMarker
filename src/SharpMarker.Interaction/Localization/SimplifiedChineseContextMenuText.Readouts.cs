namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseContextMenuText
{
    private readonly string _selectionDetail;

    public override string SelectionDetail( string tool, int count ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         _selectionDetail, tool, count );
}
