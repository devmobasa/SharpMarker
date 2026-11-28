namespace SharpMarker.Interaction.Localization;

/// <summary>The session panel's actions, prompts and summaries.</summary>
public abstract partial class SessionsText
{
    public abstract string CloseManageSessionsFirst { get; }

    public abstract string New { get; }

    public abstract string Open { get; }

    public abstract string Save { get; }

    public abstract string SaveAs { get; }

    public abstract string Rename { get; }

    public abstract string SaveSanitizedCopy { get; }
}
