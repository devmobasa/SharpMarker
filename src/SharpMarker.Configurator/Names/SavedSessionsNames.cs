namespace SharpMarker.Configurator;

/// <summary>Control names on the Session page's Saved sessions card: the card's own controls, then each session's by its position.</summary>
internal static class SavedSessionsNames
{
    internal const string Status = "saved_sessions_status";

    internal const string Refresh = "saved_sessions_refresh";

    internal const string Empty = "saved_sessions_empty";

    internal const string DisplayName = "displayName";

    internal const string SaveName = "saveName";

    internal const string DuplicateTarget = "duplicateTarget";

    internal const string Duplicate = "duplicate";

    internal const string MoveTarget = "moveTarget";

    internal const string Move = "move";

    internal const string Reveal = "reveal";

    internal const string Forget = "forget";

    internal const string Clear = "clear";

    internal const string ClearTools = "clearTools";

    internal const string ConfirmClear = "confirmClear";

    internal const string CancelClear = "cancelClear";

    internal const string Details = "details";

    private const string Prefix = "saved_session_";

    private const string Separator = "_";

    /// <summary>The name of a session's control: <c>saved_session_0_move</c> for the first session's Move.</summary>
    internal static string Of( int index, string part ) => Prefix + index + Separator + part;
}
