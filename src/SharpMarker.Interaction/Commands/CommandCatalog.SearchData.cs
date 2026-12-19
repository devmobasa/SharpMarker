using SharpMarker.Config;

namespace SharpMarker.Interaction.Commands;

public sealed partial class CommandCatalog
{
    private sealed record SearchData( SearchLabel[] Labels, string[] Keywords, string[] Shortcut, string[][] Chords, CloseCaption[] Captions );

    private readonly Dictionary<(CommandId Id, bool? On), SearchData> _searchData = [];

    private CommandDef[]? _paletteCommands;

    /// <summary>The commands the palette offers, in catalogue order.</summary>
    private CommandDef[] PaletteCommands =>
        _paletteCommands ??= [.. _commands.Where( command => command.Specification.Exposure.HasFlag( CommandVisibility.Palette ) )];

    private SearchData CachedSearch( CommandDef command, Func<string, bool>? isOn )
    {
        bool? on = command.Toggle is null ? null : isOn?.Invoke( command.Name );
        var key = (command.Id, on);
        if ( _searchData.TryGetValue( key, out var cached ) )
        {
            return cached;
        }

        var labels = SearchLabels( command, isOn );
        var keywords = SearchTokens( string.Join( ' ', command.Keywords, command.Category, command.Description,
            command.EnglishSearchText, command.Specification.InvariantAliases, OtherStateLabels( command, isOn ) ) );
        var bindings = _bindings[command.Id];
        var shortcut = Tokens( string.Join( " / ", bindings.Select( binding => binding.SearchText ) ) );
        var chords = bindings.Select( binding => Tokens( binding.SearchText ) ).ToArray( );
        var data = new SearchData( labels, keywords, shortcut, chords, CloseCaptions( command, isOn ) );
        _searchData.Add( key, data );

        return data;
    }

    private static bool MatchesChord( string[] tokens, string[][] chords ) =>
        chords.Any( words => tokens.All( token => words.Any( word => word.StartsWith( token, StringComparison.Ordinal ) ) ) );
}
