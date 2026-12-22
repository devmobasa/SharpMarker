using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed record ConfigurationIssuesNotice( string File, int Count, string FirstKey, SettingsError Error, bool NotApplied = false ) : WorkerNotice
{
    protected internal override string FormatDiagnostic( UiText text ) => Format( text, Error.ToString( ) );

    public override string Format( UiText text ) => Format( text, text.Configuration.Error( Error ) );

    private string Format( UiText text, string error )
    {
        var facts = text.Decisions.ConfigurationIssues( File, Count, FirstKey, error );

        return NotApplied ? text.Decisions.NamedProblem( facts, text.AppNotices.ConfigurationSessionUnreadable ) : facts;
    }
}

public sealed record ConfigurationFileNotice( string File, SettingsError Error, bool Reload ) : WorkerNotice
{
    protected internal override string FormatDiagnostic( UiText text ) => Format( text, Error.ToString( ) );

    public override string Format( UiText text ) => Format( text, text.Configuration.Error( Error ) );

    private string Format( UiText text, string error )
    {
        var detail = text.Decisions.NamedProblem( File, error );

        return Reload ? text.AppNotices.ConfigurationNotApplied( detail ) : text.AppNotices.ConfigurationNotRead( detail );
    }
}

public sealed record StorageDecisionNotice( long SizeMiB, long ThresholdMiB, string? File = null ) : WorkerNotice
{
    public override string Format( UiText text )
    {
        var facts = text.Decisions.StorageWarning( SizeMiB, ThresholdMiB );

        return File is null ? facts : text.Decisions.NamedProblem( File, facts );
    }
}

/// <summary>
/// A session opened from its backup, which lacks the changes made after <paramref name="SavedAt"/>. <paramref name="DamagedCopy"/> is the
/// name under which an unreadable newer file is kept.
/// </summary>
public sealed record OpenedBackupNotice( string File, DateTimeOffset SavedAt, bool Missing, string? DamagedCopy, bool UndoLost ) : WorkerNotice
{
    public override string Format( UiText text )
    {
        var decisions = text.Decisions;
        var message = decisions.NamedProblem( File, decisions.BackupOpened( SavedAt, Missing ) );
        if ( DamagedCopy is not null )
        {
            message = decisions.NamedProblem( message, decisions.KeptAs( DamagedCopy ) );
        }

        return UndoLost ? decisions.NamedProblem( message, decisions.UndoLost ) : message;
    }
}

public sealed record PageShapeLimitNotice( string Page, int Limit, int Shapes ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Decisions.NamedProblem( Page, text.Workers.SessionShapesOverLimit( Limit, Shapes ) );
}

public sealed record InterfaceFontDecisionNotice : WorkerNotice
{
    public override string Format( UiText text ) => text.Decisions.MissingFont;
}

public enum StyleFailureCause { Restore, Reload, Conflict, ConflictUnreadable }

public sealed record StyleLibraryFailureNotice( string File, StyleFailureCause Problem, SettingsError? Error ) : WorkerNotice
{
    protected internal override string FormatDiagnostic( UiText text ) => Format( text, Error?.ToString( ) ?? string.Empty );

    public override string Format( UiText text ) => Format( text, text.Configuration.Error( Error ) );

    private string Format( UiText text, string error )
    {
        var message = Problem switch
        {
            StyleFailureCause.Restore => text.AppNotices.StyleRestoreFailed( error ),
            StyleFailureCause.Reload => text.AppNotices.StyleReloadFailed( error ),
            StyleFailureCause.Conflict => text.AppNotices.StyleConflict,
            _ => text.AppNotices.StyleConflictUnreadable( error )
        };

        return text.Decisions.NamedProblem( File, message );
    }
}
