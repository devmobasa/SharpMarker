using System.Globalization;

namespace SharpMarker.Config;

/// <summary>Invariant English diagnostics for logs and CLI readers; windows format the structured status themselves.</summary>
public static class DocumentDiagnostics
{
    public static string ExceptionInvariant( string detail ) => "Save failed: " + detail;

    public static string FormatInvariant( DocumentStatus status ) => status.Kind switch
    {
        DocumentStatusKind.Loading => "Loading",
        DocumentStatusKind.Loaded => "Loaded",
        DocumentStatusKind.Unsaved => "Unsaved edits",
        DocumentStatusKind.Saved => "Saved",
        DocumentStatusKind.SavedSnapshot => "Saved snapshot · newer edits remain",
        DocumentStatusKind.ReloadBlocked => "Save or discard edits before reloading",
        DocumentStatusKind.ReloadSuperseded => "Reload left newer edits untouched",
        DocumentStatusKind.LoadRequired => status.IsStyleLibrary ? "Load the style library before saving" : "Load the configuration before saving",
        DocumentStatusKind.UnsupportedSchema => UnsupportedSchema( status ),
        DocumentStatusKind.ReadFailed => ReadFailed( status ),
        DocumentStatusKind.WriteBlocked => WriteBlocked( status ),
        DocumentStatusKind.SaveFailed => "Save failed: " + status.Error + " · edits retained",
        DocumentStatusKind.LoadedWithIssues => "Loaded with issues · " + Issues( status ),
        DocumentStatusKind.ValidationFailed => Validation( status ),
        _ => throw new ArgumentOutOfRangeException( nameof( status ) )
    };

    private static string UnsupportedSchema( DocumentStatus status )
    {
        if ( status.IsStyleLibrary )
        {
            if ( status.IsWrite )
            {
                return "Cannot replace the style library with a newer schema; use a compatible app version";
            }

            return "Cannot read the style library · use a compatible app version";
        }

        if ( status.IsWrite )
        {
            return "Cannot replace " + status.FileName + " with a newer schema; use a compatible app version";
        }

        return "Cannot read " + FileIssue( status ) + " · use a compatible app version";
    }

    private static string ReadFailed( DocumentStatus status )
    {
        if ( status.IsStyleLibrary )
        {
            return "Cannot read the style library: " + status.Error + " · replace explicitly before saving";
        }

        return "Cannot read " + FileIssue( status ) + " · replace explicitly before saving";
    }

    private static string WriteBlocked( DocumentStatus status )
    {
        if ( status.IsStyleLibrary )
        {
            return "Cannot save over the unreadable style library: " + status.Error + " · choose Replace the broken file";
        }

        return "Cannot save over " + FileIssue( status ) + " · choose Replace the broken file";
    }

    private static string FileIssue( DocumentStatus status )
    {
        var issue = status.ConfigIssues.FirstOrDefault( issue => issue.Key is null );

        return issue is null ? "" : Path.GetFileName( issue.Path ) + ": " + issue.Error;
    }

    private static string Issues( DocumentStatus status ) => string.Join( "; ", status.ConfigIssues
        .Take( DocumentStatusLimits.MaximumShownIssues )
        .Select( issue => (issue.Key ?? Path.GetFileName( issue.Path )) + ": " + issue.Error ) );

    private static string Validation( DocumentStatus status ) => status.Validation switch
    {
        DocumentValidationKind.UnsupportedLibrary => "Unsupported or empty style library.",
        DocumentValidationKind.InvalidPreset => "Invalid style preset.",
        DocumentValidationKind.InvalidPalette => "Invalid colour palette.",
        DocumentValidationKind.SlotCount => string.Format( CultureInfo.InvariantCulture, "A style library needs {0} preset slots.", status.ExpectedSlots ),
        DocumentValidationKind.InvalidSlot => "Invalid preset slot.",
        DocumentValidationKind.InvalidPolygonDefaults => "Invalid polygon defaults. (Parameter 'Polygon')",
        DocumentValidationKind.InvalidToolSnapshot => "Invalid tool snapshot.",
        _ => status.BindingIssues.IsEmpty ? "" : BindingValidation.FormatDiagnostic( status.BindingIssues[0] )
    };
}
