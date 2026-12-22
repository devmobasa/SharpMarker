using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// Boards: the most a session holds, and templates to start boards from. A template with a built-in board's id (overlay, whiteboard,
/// blackboard) sets that board's name, look and pen in a new session, the live desktop's keeping no colour or paper; any other is offered in
/// New board ›, after the built-in ones.
/// </summary>
public sealed record BoardsConfig
{
    /// <summary>The fewest boards a session may be limited to: the three built-in ones.</summary>
    public const int SmallestMaxCount = 3;

    /// <summary>The most boards a session may hold, whatever is configured.</summary>
    public const int LargestMaxCount = 99;

    /// <summary>The longest wait before the board peek shows.</summary>
    public const int LargestPeekDelayMs = 1000;

    /// <summary>The most live boards a session holds; a new or restored board beyond it is refused.</summary>
    public int MaxCount { get; init; } = 24;

    /// <summary>The board to open on, by its id, rather than overlay.defaultMode's; a template's id makes that board. None uses the default mode.</summary>
    public string? Start { get; init; }

    /// <summary>
    /// Whether a board slot key past the last board makes boards up to that slot, as Wayscriber's <c>auto_create</c>; off, it says there is
    /// no such board. Wayscriber 0.9 has it on; this version keeps it off so a slot key never adds boards unasked.
    /// </summary>
    public bool AutoCreate { get; init; }

    /// <summary>Whether Space+drag moves a board, as Wayscriber's <c>pan_enabled</c>; off, every board page shows from its start.</summary>
    public bool PanEnabled { get; init; } = true;

    /// <summary>Whether the status bar says a board was moved and offers to put it back, as Wayscriber's <c>show_pan_badge</c>.</summary>
    public bool ShowPanBadge { get; init; } = true;

    /// <summary>
    /// How long the board peek's key is held before the strip of pages shows. Zero shows it at once; most taps are shorter than the default,
    /// so they open the boards and pages panel without a flash of the strip.
    /// </summary>
    public int PeekDelayMs { get; init; } = 150;

    /// <summary>
    /// The boards Wayscriber ships, by id and name: the built-in ones, then the others New board › offers. Domain's BoardTemplates holds
    /// them; configuration does not reference it, so a test keeps the two alike.
    /// </summary>
    public static ImmutableArray<(string Id, string Name)> Shipped { get; } =
    [
        ("overlay", "Transparent"), ("whiteboard", "Whiteboard"), ("blackboard", "Blackboard"), (LocalNames.GraphPaper, "Graph paper"),
        ("blueprint", "Blueprint")
    ];

    public ImmutableArray<BoardTemplateConfig> Templates { get; init; } = [];

    /// <summary>The limit and the wait kept within their ranges, and the templates that can be used, the first of each id.</summary>
    public BoardsConfig Normalize( ) => this with
    {
        MaxCount = Math.Clamp( MaxCount, SmallestMaxCount, LargestMaxCount ),
        PeekDelayMs = Math.Clamp( PeekDelayMs, 0, LargestPeekDelayMs ),
        Start = Start
                    ?.Trim( )
                    .ToLowerInvariant( ) is { } start &&
                BoardTemplateConfig.ValidId( start )
            ? start
            : null,
        Templates = ConfigValues.Kept( Templates, UsableTemplates( ) )
    };

    private ImmutableArray<BoardTemplateConfig> UsableTemplates( ) =>
    [
        .. (Templates.IsDefault ? [] : Templates)
        .Where( template => template?.IsValid == true )
        .Select( template => template.Normalize( ) )
        .DistinctBy( template => template.Id )
    ];
}

/// <summary>
/// A board to start from: its id, name, colour (none for one the desktop shows through), paper, pen, whether it is pinned and whether its
/// pages are saved. Colours are hex, as <see cref="HexColors"/> reads them; paper is plain, grid, dots, lines, isometric-lines or
/// isometric-dots, 8 to 200 apart.
/// </summary>
public sealed record BoardTemplateConfig
{
    public const int MaximumNameCharacters = 64;

    /// <summary>The longest a board id may be.</summary>
    public const int IdLength = 32;

    /// <summary>The closest a paper's lines or dots may be.</summary>
    public const int SmallestSpacing = 8;

    /// <summary>The furthest apart a paper's lines or dots may be.</summary>
    public const int LargestSpacing = 200;

    /// <summary>The papers a template may name, in the order the board editor offers them.</summary>
    public static ImmutableArray<string> Papers { get; } =
        [TokenNames.Plain, BoardPaperNames.Grid, BoardPaperNames.Dots, BoardPaperNames.Lines, ProtocolNames.IsometricLines, ProtocolNames.IsometricDots];

    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    public string? Color { get; init; }

    public string Paper { get; init; } = TokenNames.Plain;

    public int Spacing { get; init; } = 40;

    /// <summary>A colour the pen takes on the board; without one, <see cref="PenContrast"/> decides.</summary>
    public string? PenColor { get; init; }

    /// <summary>Whether the pen takes a colour that contrasts with the board when the board has a colour and no pen colour is set.</summary>
    public bool PenContrast { get; init; } = true;

    public bool Pinned { get; init; }

    public bool Persist { get; init; } = true;

    /// <summary>Whether the template can be used: see <see cref="Problem"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsValid => Problem( ) is null;

    /// <summary>
    /// Why the template cannot be used, as data for the display owner, or none when it can. It needs a board id of lowercase letters, digits
    /// and single hyphens inside, up to 32 long; a name of 1 to 64 characters; colours as hex; a known paper 8 to 200 apart; a board colour
    /// for a pen colour, as a board the desktop shows through keeps the user's pen; and for the live desktop's board, no colour and plain
    /// paper.
    /// </summary>
    public BoardTemplateProblem? Problem( )
    {
        var normal = Normalize( );

        return normal switch
        {
            _ when !ValidId( normal.Id ) => BoardTemplateProblem.InvalidId,
            { Name.Length: < 1 or > MaximumNameCharacters } => BoardTemplateProblem.InvalidName,
            { Color: { } color } when !HexColors.IsValid( color ) => BoardTemplateProblem.InvalidColor,
            { PenColor: { } pen } when !HexColors.IsValid( pen ) => BoardTemplateProblem.InvalidPenColor,
            _ when !Papers.Contains( normal.Paper ) => BoardTemplateProblem.UnknownPaper,
            { Spacing: < SmallestSpacing or > LargestSpacing } => BoardTemplateProblem.InvalidSpacing,
            { Color: null, PenColor: not null } => BoardTemplateProblem.PenNeedsBoardColor,
            { Id: TokenNames.Overlay } when normal is { Color: not null } or { Paper: not TokenNames.Plain } =>
                BoardTemplateProblem.InvalidDesktopBoard,
            _ => null
        };
    }

    public BoardTemplateConfig Normalize( ) => this with
    {
        Id = (Id ?? "").Trim( ),
        Name = (Name ?? "").Trim( ),
        Color = Blank( Color ),
        Paper = (Paper ?? "")
        .Trim( )
        .ToLowerInvariant( ),
        PenColor = Blank( PenColor )
    };

    /// <summary>Whether <paramref name="id"/> is a board id: as Domain's BoardId, which configuration does not reference.</summary>
    public static bool ValidId( string id ) => id is { Length: > 0 and <= IdLength } &&
                                               id[0] != '-' &&
                                               id[^1] != '-' &&
                                               !id.Contains( "--" ) &&
                                               id.All( character =>
                                                   char.IsAsciiLetterLower( character ) || char.IsAsciiDigit( character ) || character == '-' );

    private static string? Blank( string? color ) => string.IsNullOrWhiteSpace( color )
        ? null
        : color
            .Trim( )
            .ToLowerInvariant( );
}

file static class LocalNames
{
    internal const string GraphPaper = "graph-paper";
}
