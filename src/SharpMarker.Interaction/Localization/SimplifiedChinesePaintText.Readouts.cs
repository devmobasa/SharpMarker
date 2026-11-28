namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChinesePaintText
{
    private readonly string _boxSize;

    public override string BoxSize( float width, float height ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _boxSize, width, height );

    private readonly string _length;

    public override string Length( float length ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _length, length );
}
