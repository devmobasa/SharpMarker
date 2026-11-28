using System.Collections.Immutable;

namespace SharpMarker.Domain;

public enum EditRefusal
{
    NoSelection, MissingTarget, DuplicateId, InvalidValue, AllLocked, NothingLocked, NeedTwoObjects, AlreadyGrouped, NoChange, NoDrawings,

    NoDrawingsWithImage, AssetLimit, AssetBudget, CounterExhausted, LastScene, SceneLimit, NoDeletedScene, InvalidName, NoHistory, InvalidHistory,

    BoardLimit, NoDeletedBoard
}

public sealed record EditResult<T>( T Value, EditRefusal? Refusal = null )
{
    public bool Success => Refusal is null;
}

public enum OrderOperation
{
    Forward, Backward, ToFront, ToBack
}
