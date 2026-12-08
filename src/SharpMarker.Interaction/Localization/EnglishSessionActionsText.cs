namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishSessionActionsText : SessionActionsText
{
    public EnglishSessionActionsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Unavailable = transform( "Session file operations are unavailable" );
        FinishTheCurrentOperationFirst = transform( "Finish the current operation first" );
        SkipTourToClear = transform( "Close Sessions and choose Skip tour before clearing your drawing." );
        SessionNameEnterToConfirmEscapeToCancel = transform( "Session name · Enter to confirm · Escape to cancel" );
        ValidNameHint = transform( "Use a name of 1–64 characters without path separators" );
        DamagedCopiesRetained = transform( "Damaged copies may keep private pages and images · Review" );
        ReviewDamagedCopies = transform( "Review damaged copies…" );
        DamagedCopiesWarning = transform( "Deleting these copies may destroy the only recovery content, including other pages. This cannot be undone." );
        DamagedCopiesSaveFirst = transform( "Your current session will be saved before these copies are deleted:" );
        DamagedCopiesUnverified = transform( "Some damaged copies could not be verified. Nothing will be deleted; refresh Session info to try again." );
        KeepDamagedCopies = transform( "Keep copies" );
        DeleteDamagedCopies = transform( "Delete listed copies" );
        EnableSavingToDeleteCopies = transform( "Enable session saving before deleting damaged copies." );
    }

    public override string FinishTheCurrentOperationFirst { get; }

    public override string SkipTourToClear { get; }

    public override string SessionNameEnterToConfirmEscapeToCancel { get; }

    public override string ValidNameHint { get; }

    public override string DamagedCopiesRetained { get; }

    public override string ReviewDamagedCopies { get; }

    public override string DamagedCopiesWarning { get; }

    public override string DamagedCopiesSaveFirst { get; }

    public override string DamagedCopiesUnverified { get; }

    public override string KeepDamagedCopies { get; }

    public override string DeleteDamagedCopies { get; }

    public override string EnableSavingToDeleteCopies { get; }

}
