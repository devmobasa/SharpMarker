namespace SharpMarker.App;

internal sealed partial record LaunchOptions
{
    internal bool Status { get; init; }

    internal bool Wait { get; init; }

    private void ValidateStatusOptions( HashSet<string> seen )
    {
        if ( Status && !seen.IsSubsetOf( [CliOptions.Status, CliOptions.Json, CliOptions.Language] ) )
        {
            throw new ArgumentException( CliText.For( Language ).Captions[CliCaption.StatusOptions] );
        }
    }
}

internal static partial class CliOptions
{
    internal const string Status = "--status";

    internal const string Wait = "--wait";
}
