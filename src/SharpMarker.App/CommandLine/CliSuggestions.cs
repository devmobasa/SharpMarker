using SharpMarker.Interaction.Commands;

namespace SharpMarker.App;

internal static class CliSuggestions
{
    private const int MaximumSuggestions = 3;

    internal static string Describe( string? language, CliCaption reason, string input, string query, IEnumerable<string> accepted )
    {
        var text = CliText.For( language );
        var description = text.Format( reason, input );
        var names = accepted
            .Select( name => (Name: name, Score: CommandNameMatch.Score( query, name )) )
            .Where( match => match.Score is not null )
            .OrderByDescending( match => match.Score )
            .ThenBy( match => match.Name.Length )
            .ThenBy( match => match.Name, StringComparer.Ordinal )
            .Take( MaximumSuggestions )
            .Select( match => match.Name )
            .ToArray( );

        return names.Length == 0 ? description : $"{description} {text.Format( CliCaption.Suggestion, string.Join( ", ", names ) )}";
    }
}
