using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Host;

internal abstract record QuestionStage
{
    internal sealed record Selecting : QuestionStage;

    internal sealed record Marking( Rect2? Region ) : QuestionStage;

    internal sealed record Finished( QuestionResult Result ) : QuestionStage;

    internal static QuestionStage Begin( QuestionTarget target ) => target == QuestionTarget.Screen ? new Marking( null ) : new Selecting( );

    internal static QuestionStage After( QuestionStage stage, QuestionEvent change ) => (stage, change) switch
    {
        (Selecting, QuestionEvent.Picked picked ) => new Marking( picked.Region ),
        (Selecting or Marking, QuestionEvent.Ended ended ) => new Finished( ended.Result ),
        _ => stage
    };
}

internal abstract record QuestionEvent
{
    internal sealed record Picked( Rect2 Region ) : QuestionEvent;

    internal sealed record Ended( QuestionResult Result ) : QuestionEvent;
}
