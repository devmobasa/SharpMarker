using SharpMarker.Interaction.Localization;
namespace SharpMarker.Interaction.Operations;

public sealed record AboutClipboardFailedNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.AboutClipboardFailed( Reason.Format( text ) );
}

public sealed record FallbackChooserFailedNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.FallbackChooserFailed( Reason.Format( text ) );
}

public sealed record SettingsFailedNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.SettingsFailed( Reason.Format( text ) );
}

public sealed record SettingsIncompleteNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.SettingsIncomplete( Reason.Format( text ) );
}

public sealed record AboutFailedNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.AboutFailed( Reason.Format( text ) );
}

public sealed record AboutIncompleteNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.AboutIncomplete( Reason.Format( text ) );
}

public sealed record FolderOpenFailedNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.FolderOpenFailed( Reason.Format( text ) );
}

public sealed record DrawingsUnavailableNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.DrawingsUnavailable( Reason.Format( text ) );
}
