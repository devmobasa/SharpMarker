using SharpMarker.Config;
using InteractionTokens = global::SharpMarker.Interaction.Names;

namespace SharpMarker.App;

/// <summary>Whether a configuration says which session to use: an unreadable file, or an invalid session setting, picks no fallback.</summary>
internal static class SessionConfigPolicy
{
    internal static bool HasInvalidSessionConfiguration( ConfigLoadResult loaded ) => loaded.HasFileError ||
                                                                                      loaded.Issues.Any( issue =>
                                                                                          issue.Key == InteractionTokens.TokenNames.Session ||
                                                                                          issue.Key?.StartsWith( LocalNames.Session,
                                                                                              StringComparison.Ordinal ) ==
                                                                                          true );

    internal static void RefuseInvalidConfiguration( ConfigLoadResult loaded )
    {
        if ( HasInvalidSessionConfiguration( loaded ) )
        {
            throw new InvalidOperationException( "Session configuration could not be read; refusing to select a fallback session target." );
        }
    }
}

file static class LocalNames
{
    internal const string Session = "session.";
}
