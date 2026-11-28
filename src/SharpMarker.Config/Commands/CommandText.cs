using System.Collections.Frozen;

namespace SharpMarker.Config;

/// <summary>Display metadata keyed by stable command identity; CLI specifications remain canonical English.</summary>
public sealed record CommandCaption( string Label, string Category, string Keywords )
{
    public string Description { get; init; } = "";

    /// <summary>A two-state command's translated labels for what it does next; none for other commands.</summary>
    public ToggleLabels? Toggle { get; init; }
}

public abstract class CommandText
{
    public abstract IReadOnlyDictionary<CommandId, CommandCaption> Entries { get; }
}

/// <summary>The immutable English command catalogue, also the source for mechanically transformed test catalogues.</summary>
public sealed class EnglishCommandText : CommandText
{
    public static EnglishCommandText Instance { get; } = new( );

    public EnglishCommandText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Entries = CommandSpecifications.All.ToFrozenDictionary( command => command.Id,
            command => new CommandCaption( transform( command.Label ), transform( command.Category ), transform( command.Keywords ) )
            {
                Description = command.Description.Length == 0 ? "" : transform( command.Description ),
                Toggle = command.Toggle is { } toggle ? new( transform( toggle.WhileOff ), transform( toggle.WhileOn ) ) : null
            } );
    }

    public override IReadOnlyDictionary<CommandId, CommandCaption> Entries { get; }
}
