using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Domain;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Localization;

public abstract class MenuText
{
    public abstract string SearchAllCommands { get; }

    public abstract IReadOnlyDictionary<string, string> Panes { get; }

    public abstract IReadOnlyDictionary<BoardId, string> BoardTemplates { get; }

    public abstract string Rename { get; }

    public abstract string EditBoard { get; }

    public abstract string DuplicateBoard { get; }

    public abstract string Unpin { get; }

    public abstract string PinToTop { get; }

    public abstract string MoveUp { get; }

    public abstract string MoveDown { get; }

    public abstract string DeleteMore { get; }

    public abstract string Duplicate { get; }

    public abstract string MoveEarlier { get; }

    public abstract string MoveLater { get; }

    public abstract string UseBoardAppearance { get; }

    public abstract string Delete { get; }

    public abstract string DeleteBoard( string name, int pages );
}

public sealed class EnglishMenuText : MenuText
{
    private readonly string _deleteEmpty;

    private readonly string _deletePage;

    private readonly string _deletePages;

    public EnglishMenuText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        var panes = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [TokenNames.Tool] = "Tool",
            [TokenNames.Selection] = "Selection",
            [TokenNames.Background] = "Board",
            [TokenNames.Present] = "Presentation",
            [TokenNames.Zoom] = "Zoom",
            [TokenNames.Scenes] = "Pages",
            [TokenNames.Insert] = "Insert",
            [TokenNames.Share] = "Share",
            [TokenNames.Session] = "Sessions",
            [ProtocolNames.NewBoard] = "New board",
            [ProtocolNames.MovePage] = "Move to board",
            [ProtocolNames.CopyPage] = "Copy to board"
        };
        Panes = panes.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
        BoardTemplates = SharpMarker.Domain.BoardTemplates.Definitions.ToFrozenDictionary( board => board.Id, board => transform( board.Name ) );
        SearchAllCommands = transform( "Search all commands…" );
        Rename = transform( "Rename…" );
        EditBoard = transform( "Edit board…" );
        DuplicateBoard = transform( "Duplicate board" );
        Unpin = transform( "Unpin" );
        PinToTop = transform( "Pin to the top" );
        MoveUp = transform( "Move up" );
        MoveDown = transform( "Move down" );
        DeleteMore = transform( "Delete…" );
        Duplicate = transform( "Duplicate" );
        MoveEarlier = transform( "Move earlier" );
        MoveLater = transform( "Move later" );
        UseBoardAppearance = transform( "Use board appearance" );
        Delete = transform( "Delete" );
        _deleteEmpty = transform( "Delete {0}" );
        _deletePage = transform( "Delete {0} and its page" );
        _deletePages = transform( "Delete {0} and its {1} pages" );
    }

    public override IReadOnlyDictionary<string, string> Panes { get; }

    public override IReadOnlyDictionary<BoardId, string> BoardTemplates { get; }

    public override string SearchAllCommands { get; }

    public override string Rename { get; }

    public override string EditBoard { get; }

    public override string DuplicateBoard { get; }

    public override string Unpin { get; }

    public override string PinToTop { get; }

    public override string MoveUp { get; }

    public override string MoveDown { get; }

    public override string DeleteMore { get; }

    public override string Duplicate { get; }

    public override string MoveEarlier { get; }

    public override string MoveLater { get; }

    public override string UseBoardAppearance { get; }

    public override string Delete { get; }

    public override string DeleteBoard( string name, int pages )
    {
        if ( pages == 0 )
        {
            return string.Format( CultureInfo.InvariantCulture, _deleteEmpty, name );
        }

        return string.Format( CultureInfo.InvariantCulture, pages == 1 ? _deletePage : _deletePages, name, pages );
    }
}
