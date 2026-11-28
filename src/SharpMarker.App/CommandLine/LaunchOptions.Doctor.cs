namespace SharpMarker.App;

internal sealed partial record LaunchOptions
{
    /// <summary><c>--doctor</c>: print the diagnostics report and exit 0; no overlay, lock or user state is involved.</summary>
    internal bool Doctor { get; init; }

    /// <summary><c>--json</c>: with <c>--doctor</c>, print the report as JSON.</summary>
    internal bool Json { get; init; }

    /// <summary>The report stands alone: <c>--json</c> is its only companion, and <c>--json</c> means nothing without it.</summary>
    private void ValidateDoctor( bool overlayOptions )
    {
        if ( Json && !Doctor )
        {
            throw new ArgumentException( "--json requires --doctor." );
        }

        if ( Doctor && HasOtherThanDoctor( overlayOptions ) )
        {
            throw new ArgumentException( "--doctor can be combined only with --json." );
        }
    }

    private bool HasOtherThanDoctor( bool overlayOptions ) =>
        overlayOptions ||
        Control is not null ||
        Config is not null ||
        PrintConfig ||
        About ||
        CheckUpdate ||
        Help ||
        Version ||
        PrintBinds is not null ||
        Setup is not null ||
        ListCommands ||
        ListLanguages ||
        Frozen;
}
