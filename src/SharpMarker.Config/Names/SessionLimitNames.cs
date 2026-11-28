namespace SharpMarker.Config;

public static class SessionLimitNames
{
    public const string MaxShapesPerPage = "maxShapesPerPage";

    public const string MaxPersistedUndoDepth = "maxPersistedUndoDepth";

    public const string MaxFileSizeMb = "maxFileSizeMb";

    public const string ShapesPath = "session." + MaxShapesPerPage;

    public const string UndoPath = "session." + MaxPersistedUndoDepth;
}
