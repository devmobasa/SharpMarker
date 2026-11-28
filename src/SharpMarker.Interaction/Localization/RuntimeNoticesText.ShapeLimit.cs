using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public abstract partial class RuntimeNoticesText
{
    public abstract string ShapesPerPageLimitReached( int limit );
}

public sealed partial class EnglishRuntimeNoticesText
{
    private readonly string _shapesPerPageLimitReached;

    public override string ShapesPerPageLimitReached( int limit ) =>
        string.Format( CultureInfo.InvariantCulture, _shapesPerPageLimitReached, limit );
}

public sealed partial class SimplifiedChineseRuntimeNoticesText
{
    private readonly string _shapesPerPageLimitReached;

    public override string ShapesPerPageLimitReached( int limit ) =>
        string.Format( CultureInfo.InvariantCulture, _shapesPerPageLimitReached, limit );
}
