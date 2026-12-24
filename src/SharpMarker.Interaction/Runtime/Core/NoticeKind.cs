namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The notices whose lifetime depends on the action that produced them, independently of their wording.</summary>
internal enum NoticeKind
{
    General, PolygonDraft, Passthrough, Freeze, ReplayUnavailable, RecordingPortalPurpose, InstalledRelease
}
