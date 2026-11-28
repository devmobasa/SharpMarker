using SharpMarker.Config;

namespace SharpMarker.Configurator;

public abstract partial class DocumentText
{
    public abstract ConfigurationNoticesText Notices { get; }

    public abstract string IssueList( IEnumerable<string> issues );

    public string Format( DocumentStatus status, KeybindingsText keybindings, CommandText commands ) => status.Kind switch
    {
        DocumentStatusKind.Loading => Loading,
        DocumentStatusKind.Loaded => Loaded,
        DocumentStatusKind.Unsaved => Unsaved,
        DocumentStatusKind.Saved => Saved,
        DocumentStatusKind.SavedSnapshot => SavedSnapshot,
        DocumentStatusKind.ReloadBlocked => ReloadBlocked,
        DocumentStatusKind.ReloadSuperseded => ReloadSuperseded,
        DocumentStatusKind.LoadRequired => status.IsStyleLibrary ? StylesLoadRequired : ConfigLoadRequired,
        DocumentStatusKind.UnsupportedSchema => UnsupportedSchema( status ),
        DocumentStatusKind.ReadFailed => ReadFailed( status ),
        DocumentStatusKind.WriteBlocked => WriteBlocked( status ),
        DocumentStatusKind.SaveFailed => SaveFailed( Notices.Error( status.Error ) ),
        DocumentStatusKind.LoadedWithIssues => LoadedIssues( ConfigurationIssues( status ) ),
        DocumentStatusKind.ValidationFailed => ValidationFailed( status, keybindings, commands ),
        _ => throw new ArgumentOutOfRangeException( nameof( status ) )
    };

    public string ValidationProblem( DocumentValidationKind kind, int expectedSlots ) => kind switch
    {
        DocumentValidationKind.UnsupportedLibrary => UnsupportedLibrary,
        DocumentValidationKind.InvalidPreset => InvalidPreset,
        DocumentValidationKind.InvalidPalette => InvalidPalette,
        DocumentValidationKind.SlotCount => SlotCount( expectedSlots ),
        DocumentValidationKind.InvalidSlot => InvalidSlot,
        DocumentValidationKind.InvalidPolygonDefaults => InvalidPolygonDefaults,
        DocumentValidationKind.InvalidToolSnapshot => InvalidToolSnapshot,
        _ => throw new ArgumentOutOfRangeException( nameof( kind ) )
    };

    private string UnsupportedSchema( DocumentStatus status )
    {
        if ( status.IsStyleLibrary )
        {
            return status.IsWrite ? StylesUnsupportedWrite : StylesUnsupportedRead;
        }

        return status.IsWrite ? ConfigUnsupportedWrite( status.FileName ?? "" ) : ConfigUnsupportedRead( FileIssue( status ) );
    }

    private string ReadFailed( DocumentStatus status ) =>
        status.IsStyleLibrary ? StylesReadFailed( Notices.Error( status.Error ) ) : ConfigReadFailed( FileIssue( status ) );

    private string WriteBlocked( DocumentStatus status ) =>
        status.IsStyleLibrary ? StylesWriteBlocked( Notices.Error( status.Error ) ) : ConfigWriteBlocked( FileIssue( status ) );

    private string FileIssue( DocumentStatus status )
    {
        var issue = status.ConfigIssues.FirstOrDefault( issue => issue.Key is null );

        return issue is null ? "" : Notices.FileIssue( issue );
    }

    private string ConfigurationIssues( DocumentStatus status ) => IssueList( status.ConfigIssues
        .Take( DocumentStatusLimits.MaximumShownIssues )
        .Select( issue => Issue( issue.Key ?? Path.GetFileName( issue.Path ), Notices.Error( issue.Error ) ) ) );

    private string ValidationFailed( DocumentStatus status, KeybindingsText keybindings, CommandText commands )
    {
        if ( status.Validation is { } validation )
        {
            return ValidationProblem( validation, status.ExpectedSlots );
        }

        return status.BindingIssues.IsEmpty ? "" : keybindings.Issue( status.BindingIssues[0], commands );
    }
}

public sealed partial class EnglishDocumentText : DocumentText
{
    private string _issueSeparator = "";

    public override ConfigurationNoticesText Notices { get; }

    public override string IssueList( IEnumerable<string> issues ) => string.Join( _issueSeparator, issues );
}
