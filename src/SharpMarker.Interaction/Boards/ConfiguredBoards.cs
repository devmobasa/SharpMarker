using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Interaction.Boards;

/// <summary>The boards the configuration's templates make: the built-in ones as a new session has them, and the ones New board › offers.</summary>
public static class ConfiguredBoards
{
    /// <summary>
    /// The built-in boards, each as a template with its id sets it: the live desktop's name, pin and saving, and for the others their look and
    /// pen too.
    /// </summary>
    internal static ImmutableArray<Board> BuiltIns( BoardsConfig config ) =>
    [
        .. BoardTemplates.BuiltIns.Select( board =>
            config.Templates.FirstOrDefault( template => template.Id == board.Id.Value ) is { } template ? Apply( board, template ) : board )
    ];

    /// <summary>
    /// What New board › offers, in the built-in order: Whiteboard and Blackboard as their templates set them, Graph paper and Blueprint or a
    /// template with one of their ids in their place, then each other template.
    /// </summary>
    public static ImmutableArray<Board> Definitions( BoardsConfig config )
    {
        var builtIns = BuiltIns( config );
        var configured = Configured( config );

        return
        [
            .. BoardTemplates.Definitions.Select( shipped => builtIns.FirstOrDefault( board => board.Id == shipped.Id ) ??
                                                             configured.FirstOrDefault( board => board.Id == shipped.Id ) ?? shipped ),
            .. configured.Where( board => BoardTemplates.Definitions.All( shipped => shipped.Id != board.Id ) )
        ];
    }

    /// <summary>The board starting on <paramref name="id"/> makes: the one New board › offers with that id; none for a built-in board's.</summary>
    internal static Board? Made( BoardsConfig config, string? id ) => id is null || BoardTemplates.BuiltIns.Any( board => board.Id.Value == id )
        ? null
        : Definitions( config )
            .FirstOrDefault( board => board.Id.Value == id );

    /// <summary>The templates that are not for a built-in board, as boards.</summary>
    private static ImmutableArray<Board> Configured( BoardsConfig config ) =>
    [
        .. config
            .Templates.Where( template => BoardTemplates.BuiltIns.All( board => board.Id.Value != template.Id ) )
            .Select( template => Apply( BoardTemplates.Whiteboard with { Id = new( template.Id ) }, template ) )
    ];

    private static Board Apply( Board board, BoardTemplateConfig template )
    {
        var named = board with { Name = template.Name, Pinned = template.Pinned, Persist = template.Persist };

        return board.Id == BoardId.Overlay
            ? named
            : named with
            {
                Look = new( Color( template.Color ), new( Kind( template.Paper ), template.Spacing ) ),
                Pen = new( Color( template.PenColor ), template.PenContrast )
            };
    }

    private static Rgba? Color( string? hex ) => Rgba.TryParseHex( hex, out var color ) ? color : null;

    private static PaperKind Kind( string paper ) => paper switch
    {
        BoardPaperNames.Grid => PaperKind.Grid,
        BoardPaperNames.Dots => PaperKind.Dots,
        BoardPaperNames.Lines => PaperKind.Lines,
        ConfigTokens.ProtocolNames.IsometricLines => PaperKind.IsometricLines,
        ConfigTokens.ProtocolNames.IsometricDots => PaperKind.IsometricDots,
        _ => PaperKind.Plain
    };
}
