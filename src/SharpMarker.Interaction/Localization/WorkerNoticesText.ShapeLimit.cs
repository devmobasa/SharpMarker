using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public abstract partial class WorkerNoticesText
{
    public abstract string SessionShapesOverLimit( int limit, int shapes );
}

public sealed partial class EnglishWorkerNoticesText
{
    private readonly string _sessionShapesOverLimit;

    public override string SessionShapesOverLimit( int limit, int shapes ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionShapesOverLimit, limit, shapes );
}

public sealed partial class SimplifiedChineseWorkerNoticesText
{
    private readonly string _sessionShapesOverLimit;

    public override string SessionShapesOverLimit( int limit, int shapes ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionShapesOverLimit, limit, shapes );
}
