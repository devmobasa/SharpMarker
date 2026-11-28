namespace SharpMarker.Config;

public enum FontCatalogIssueKind
{
    Unavailable,
    NoFonts
}

/// <summary>A font enumeration failure retained as data until the receiving interface formats it.</summary>
public sealed record FontCatalogIssue( FontCatalogIssueKind Kind, string Detail = "" )
{
    // Invariant diagnostics do not select a display catalogue; interfaces use Format with their selected text.
    public string Diagnostic => Kind switch
    {
        FontCatalogIssueKind.NoFonts => "No installed fonts were found; using generic font fallbacks.",
        _ => $"Font catalogue unavailable; using generic font fallbacks. {Detail}"
    };

    public string Format( ConfigurationNoticesText text )
    {
        if ( Kind == FontCatalogIssueKind.NoFonts )
        {
            return text.NoInstalledFonts;
        }

        return text.FontCatalogueUnavailable( Detail );
    }
}
