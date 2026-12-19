using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.Interaction.Commands;

public sealed partial class CommandCatalog
{
    private readonly ImmutableArray<CommandDef> _commands;

    private readonly Dictionary<CommandId, ImmutableArray<ParsedChord>> _bindings = [];

    private readonly Dictionary<KeyChord, CommandDef> _owners = [];

    private readonly Dictionary<KeyChord, ImmutableArray<CommandDef>> _groups = [];

    private readonly HashSet<KeyChord> _explicitChords = [];

    private readonly Dictionary<KeyChord, List<CommandDef>> _conflicts = [];

    private readonly bool _shapeDragModifierKeys;

    private readonly HashSet<CommandId> _dragCommands;

    /// <summary>Each command by its name and by its id, the first command in the catalogue for a key two of them share.</summary>
    private readonly Dictionary<string, CommandDef> _byName = new( StringComparer.Ordinal );

    public ImmutableArray<string> BindingIssues { get; }

    public ImmutableArray<CommandDef> All => _commands;

    private static readonly CommandChordGroup[] DefaultGroups =
        [.. CommandSpecifications.DefaultChordGroups.Select( group => new CommandChordGroup( group.Binding, group.Commands ) )];

    private static readonly Modifiers[] ShapeDragModifiers = [Modifiers.Ctrl, Modifiers.Shift, Modifiers.Ctrl | Modifiers.Shift];

    public CommandCatalog( AppConfig config, CommandText commandText, DragText dragText, IEnumerable<CommandChordGroup>? defaultGroups = null )
    {
        _shapeDragModifierKeys = config.Drawing.ShapeDragModifierKeys;
        _commands = [.. CommandDefinitions.All.Select( command => WithDragMapping( WithCaption( command, commandText ), config.Drawing, dragText ) )];
        foreach ( var command in _commands )
        {
            _byName.TryAdd( command.Name, command );
            _byName.TryAdd( command.Id.Value, command );
        }

        _dragCommands = FindDragCommands( config.Drawing, dragText.Shortcuts );
        var issues = ImmutableArray.CreateBuilder<string>( );
        var configured = config
            .KeybindingOrder.Concat( config.Keybindings.Keys.OrderBy( id => id.Value, StringComparer.Ordinal ) )
            .Distinct( );

        var order = configured
            .Select( id => _commands.FirstOrDefault( command => command.Id == id ) )
            .Where( command => command is not null )
            .Cast<CommandDef>( )
            .Concat( _commands )
            .DistinctBy( command => command.Id );

        foreach ( var command in order )
        {
            var bindings = ImmutableArray.CreateBuilder<ParsedChord>( );
            var overridden = config.Keybindings.TryGetValue( command.Id, out var custom );
            var strings = overridden ? custom : command.Specification.DefaultBindings;
            if ( overridden && !command.Specification.Bindable && !strings.IsEmpty )
            {
                issues.Add( command.Id.Value + ": this command cannot be bound" );
            }

            foreach ( var text in command.Specification.Bindable ? strings.Where( text => !string.IsNullOrWhiteSpace( text ) ) : [] )
            {
                if ( !KeyChordParser.TryParse( text, out var parsed, out var error ) )
                {
                    issues.Add( $"{command.Id.Value}: {error}" );

                    continue;
                }

                if ( _owners.TryGetValue( parsed.Chord, out var existing ) )
                {
                    if ( !overridden &&
                         !config.Keybindings.ContainsKey( existing.Id ) &&
                         CommandSpecifications.SharesDefaultChord( parsed.Display, existing.Id, command.Id ) )
                    {
                        bindings.Add( parsed );

                        continue;
                    }

                    if ( existing.Id != command.Id )
                    {
                        issues.Add( $"{parsed.Display}: {command.Id.Value} conflicts with {existing.Id.Value}" );
                        AddConflict( parsed.Chord, command );
                    }

                    continue;
                }

                _owners.Add( parsed.Chord, command );
                bindings.Add( parsed );
                if ( overridden )
                {
                    _explicitChords.Add( parsed.Chord );
                }
            }

            _bindings.Add( command.Id, bindings.ToImmutable( ) );
        }

        foreach ( var id in config.Keybindings.Keys.Where( id => !_bindings.ContainsKey( id ) ) )
        {
            issues.Add( $"Unknown command: {id.Value}" );
        }

        InstallGroups( config, (defaultGroups ?? [])
            .Concat( DefaultGroups )
            .DistinctBy( group => group.Binding ) );

        BindingIssues = issues.ToImmutable( );
    }

    /// <summary>The command with its text in the catalogue's language; the English text stays searchable from its specification.</summary>
    private static CommandDef WithCaption( CommandDef command, CommandText text )
    {
        var caption = text.Entries[command.Id];
        var english = command.Specification;

        return command with
        {
            Label = caption.Label,
            Category = caption.Category,
            Keywords = caption.Keywords,
            Description = caption.Description,
            Toggle = caption.Toggle,
            EnglishSearchText = string.Join( ' ', english.Label, english.Category, english.Keywords, english.Description ),
            HelpSearchText = TranslatedHelpSearch( english, caption )
        };
    }

    private static string TranslatedHelpSearch( CommandSpecification command, CommandCaption caption )
    {
        if ( caption.Label == command.Label && caption.Category == command.Category &&
             caption.Keywords == command.Keywords && caption.Description == command.Description )
        {
            return "";
        }

        return string.Join( ' ', caption.Keywords, caption.Description, command.Label, command.Category, command.Keywords, command.Description );
    }

    public CommandDef Get( string name ) => _byName[name];

    public ImmutableArray<ParsedChord> Bindings( CommandId id ) => _bindings[id];

    /// <summary>A command's keys as the palette and the swatch picker show them, or empty with none.</summary>
    internal string ShownKeys( CommandId id ) => string.Join( " / ", Bindings( id ).Select( chord => chord.Display ) );

    public IReadOnlyList<CommandDef> Matches( KeyEvent input )
    {
        var owners = Owners( input );

        return input.Repeat ? [.. owners.Where( command => command.Specification.Repeatable )] : owners;
    }

    /// <summary>A held shape's plain style keys replace default Ctrl/Shift chords; accepted user chords keep their exact resolution.</summary>
    internal KeyEvent ResolveShapeDragKey( KeyEvent input, bool shapeDrag )
    {
        if ( !_shapeDragModifierKeys || !shapeDrag || (input.Mods & (Modifiers.Alt | Modifiers.Super)) != Modifiers.None ||
             _explicitChords.Contains( new( input.Key, input.Mods ) ) )
        {
            return input;
        }

        var plain = input with { Mods = Modifiers.None };
        var owners = Owners( plain );

        return owners.Any( IsShapeStyleCommand ) ? plain : input;
    }

    private static bool IsShapeStyleCommand( CommandDef command )
    {
        if ( command.Name is CommandNames.IncreaseThickness or CommandNames.DecreaseThickness )
        {
            return true;
        }

        return QuickColorKeys.Commands.Contains( command.Name );
    }

    /// <summary>The commands owning this pressed chord, even when a held repeat cannot run them again.</summary>
    internal IReadOnlyList<CommandDef> Owners( KeyEvent input )
    {
        if ( !input.Pressed )
        {
            return [];
        }

        var key = new KeyChord( input.Key, input.Mods );
        if ( _groups.TryGetValue( key, out var group ) )
        {
            return group;
        }

        return _owners.TryGetValue( key, out var command ) ? new[] { command } : [];
    }

    private void InstallGroups( AppConfig config, IEnumerable<CommandChordGroup> groups )
    {
        var configured = config
            .Keybindings.Values.SelectMany( bindings => bindings )
            .Select( text => KeyChordParser.TryParse( text, out var parsed, out _ ) ? parsed.Chord : ( KeyChord? ) null )
            .ToHashSet( );

        foreach ( var group in groups )
        {
            if ( !KeyChordParser.TryParse( group.Binding, out var parsed, out var error ) || group.Commands.IsDefaultOrEmpty )
            {
                throw new ArgumentException( error ?? "Chord groups must have commands", nameof( groups ) );
            }

            var commands = group
                .Commands.Distinct( )
                .Select( id => _commands.First( command => command.Id == id ) )
                .Where( command => !config.Keybindings.ContainsKey( command.Id ) )
                .ToImmutableArray( );

            if ( configured.Contains( parsed.Chord ) || commands.IsEmpty )
            {
                continue;
            }

            _groups.Add( parsed.Chord, commands );
            foreach ( var command in commands )
            {
                if ( !_bindings[command.Id]
                        .Any( binding => binding.Chord == parsed.Chord ) )
                {
                    _bindings[command.Id] = _bindings[command.Id]
                        .Add( parsed );
                }
            }
        }
    }

    public IReadOnlyList<CommandDef> Help( ) => _commands
        .Where( command => IsShownInHelp( command ) )
        .ToArray( );

    private bool IsShownInHelp( CommandDef command ) => command.Specification.Exposure.HasFlag( CommandVisibility.Help ) &&
        (command.Specification.ShowInHelpWithoutBinding || command.HelpBindingOverride is not null || !_bindings[command.Id].IsEmpty ||
         _dragCommands.Contains( command.Id ));

    /// <summary>
    /// The palette's commands matching <paramref name="query"/>, best first. A toggle's label for its current state counts as a label and the
    /// other state's label as an alias; <paramref name="isOn"/> reads a toggle's state by command name, and without it both count as labels.
    /// </summary>
    public IReadOnlyList<CommandDef> Search( string query, Func<string, bool>? isOn = null )
    {
        var tokens = SearchTokens( query );
        var phrase = string.Join( ' ', tokens );
        var shortcutQuery = IsShortcutQuery( tokens );
        var ranked = new List<(CommandDef Command, int Score, int Order)>( );
        var palette = PaletteCommands;
        if ( tokens.Length == 0 )
        {
            return palette;
        }

        for ( var index = 0; index < palette.Length; index++ )
        {
            var command = palette[index];
            var data = CachedSearch( command, isOn );
            if ( shortcutQuery && !MatchesChord( tokens, data.Chords ) )
            {
                continue;
            }

            var score = Score( tokens, shortcutQuery, data.Labels, data.Keywords, data.Shortcut );
            if ( score >= 0 )
            {
                ranked.Add( (command, score + ExactLabelBonus( data.Labels, phrase ), index) );
            }
        }

        return ranked
            .OrderByDescending( item => item.Score )
            .ThenBy( item => item.Order )
            .Select( item => item.Command )
            .ToArray( );
    }

    private static int Score( string[] tokens, bool shortcutQuery, SearchLabel[] labels, string[] keywords, string[] shortcut )
    {
        var total = 0;
        foreach ( var token in tokens )
        {
            var score = 0;
            foreach ( var label in labels )
            {
                score = Math.Max( score, TokenScore( token, shortcutQuery, label.Text, label.Words, keywords, shortcut ) );
            }

            if ( score == 0 )
            {
                return -1;
            }

            total += score;
        }

        return total;
    }

    private static int TokenScore( string token, bool shortcutQuery, string label, string[] words, string[] keywords, string[] shortcut )
    {
        if ( shortcutQuery )
        {
            return LocalNames.ShortcutScore;
        }

        if ( label.StartsWith( token, StringComparison.Ordinal ) )
        {
            return LocalNames.LabelPrefixScore;
        }

        if ( HasWordPrefix( words, token ) )
        {
            return LocalNames.LabelWordScore;
        }

        if ( HasWordPrefix( keywords, token ) )
        {
            return LocalNames.KeywordScore;
        }

        if ( HasPrefix( shortcut, token ) )
        {
            return LocalNames.ShortcutScore;
        }

        return label.Contains( token, StringComparison.Ordinal ) ? LocalNames.LabelSubstringScore : 0;
    }

    /// <summary>A word starts with the token, or has it at a CJK character when the token starts with one; a loop, so that no closure is made.</summary>
    private static bool HasWordPrefix( string[] words, string token )
    {
        foreach ( var word in words )
        {
            if ( CjkSearch.HasWordPrefix( word, token ) )
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasPrefix( string[] words, string token )
    {
        foreach ( var word in words )
        {
            if ( word.StartsWith( token, StringComparison.Ordinal ) )
            {
                return true;
            }
        }

        return false;
    }

    private static string[] Tokens( string text ) => text
        .ToLowerInvariant( )
        .Replace( '+', ' ' )
        .Replace( '/', ' ' )
        .Split( ( char[]? ) null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

    /// <summary>A query naming a modifier searches the keys alone.</summary>
    private static bool IsShortcutQuery( string[] tokens ) => tokens.Any( token => token is LocalNames.Ctrl or LocalNames.Alt or LocalNames.Shift );

    /// <summary>Uses the same owners and shared groups as input routing.</summary>
    public EffectiveBinding? EffectiveBinding( KeyChord chord )
    {
        var owners = CommandsFor( chord );
        if ( owners.IsEmpty )
        {
            return null;
        }

        var display = Bindings( owners[0].Id ).First( binding => binding.Chord == chord ).Display;
        var source = _explicitChords.Contains( chord ) ? ShortcutSource.Configuration : ShortcutSource.Default;
        var conflicts = _conflicts.TryGetValue( chord, out var displaced ) ? displaced.ToImmutableArray( ) : [];

        return new( chord, display, source, owners, conflicts );
    }

    public IEnumerable<EffectiveBinding> EffectiveBindings( ) => _owners.Keys
        .Union( _groups.Keys )
        .Select( chord => EffectiveBinding( chord )! );

    private IEnumerable<KeymapBinding> KeymapBindings( )
    {
        var bindings = EffectiveBindings( ).ToDictionary( binding => binding.Chord );
        var exit = Get( CommandNames.Exit );
        var escape = new KeyChord( KeyCode.Escape, Modifiers.None );
        bindings.TryAdd( escape, new( escape, KeyNames.Escape, ShortcutSource.Default, [exit], [] ) );

        var drag = ShapeDragBindings( bindings ).ToDictionary( row => row.Binding.Chord );

        return bindings.Values
            .Select( binding => OrdinaryBinding( binding, exit, IsCanvasEscape( binding ), drag.ContainsKey( binding.Chord ) ) )
            .Concat( drag.Values );
    }

    // Forwarded shortcuts get a turn before the canvas handles Escape.
    private static bool IsCanvasEscape( EffectiveBinding binding ) =>
        KeyChord.IsCanvasEscape( binding.Chord.Key ) && !binding.Commands.Any( command => command.Specification.Forwarded );

    private IEnumerable<KeymapBinding> ShapeDragBindings( Dictionary<KeyChord, EffectiveBinding> bindings )
    {
        if ( !_shapeDragModifierKeys )
        {
            yield break;
        }

        foreach ( var binding in bindings.Values.Where( binding => binding.Chord.Modifiers == Modifiers.None ) )
        {
            foreach ( var modifiers in ShapeDragModifiers )
            {
                var input = new KeyEvent( 0, binding.Chord.Key, "", Pressed: true, Repeat: false, modifiers );
                if ( KeyChord.IsCanvasEscape( input.Key ) || ResolveShapeDragKey( input, shapeDrag: true ).Mods == modifiers )
                {
                    continue;
                }

                var chord = binding.Chord with { Modifiers = modifiers };
                var prefix = modifiers.ToString( ).Replace( ", ", "+", StringComparison.Ordinal );
                var display = bindings.GetValueOrDefault( chord )?.Display ?? $"{prefix}+{binding.Display}";

                yield return new( binding with { Chord = chord, Display = display, Conflicts = [] }, KeymapScope.ShapeDrag );
            }
        }
    }

    private ImmutableArray<CommandDef> CommandsFor( KeyChord chord )
    {
        if ( _groups.TryGetValue( chord, out var group ) )
        {
            return group;
        }

        return _owners.TryGetValue( chord, out var command ) ? [command] : [];
    }

    private void AddConflict( KeyChord chord, CommandDef command )
    {
        if ( !_conflicts.TryGetValue( chord, out var displaced ) )
        {
            displaced = [];
            _conflicts.Add( chord, displaced );
        }

        if ( !displaced.Contains( command ) )
        {
            displaced.Add( command );
        }
    }
}

public sealed record CommandChordGroup( string Binding, ImmutableArray<CommandId> Commands );

file static class LocalNames
{
    internal const int LabelPrefixScore = 100;

    internal const int LabelWordScore = 75;

    internal const int KeywordScore = 50;

    internal const int ShortcutScore = 40;

    internal const int LabelSubstringScore = 25;

    internal const string Alt = "alt";

    internal const string Ctrl = "ctrl";

    internal const string Shift = "shift";
}

public enum ShortcutSource
{
    Default, Configuration
}

/// <summary>A chord's effective candidates in routing order, with the origin and any commands displaced by a conflicting binding.</summary>
public sealed record EffectiveBinding( KeyChord Chord, string Display, ShortcutSource Source, ImmutableArray<CommandDef> Commands,
    ImmutableArray<CommandDef> Conflicts );
