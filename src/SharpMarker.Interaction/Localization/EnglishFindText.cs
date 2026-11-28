using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class EnglishFindText : FindText
{
    private readonly string _count;

    public EnglishFindText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _count = transform( "{0}/{1}" );
        Placeholder = transform( "Find text…" );
        NoMatches = transform( "No matches" );
        Searching = transform( "Searching…" );
        ThisPage = transform( "This page" );
        AllBoards = transform( "All boards" );
        Previous = transform( "Previous match · Shift+Enter" );
        Next = transform( "Next match · Enter" );
        Close = transform( "Close · Escape" );
    }

    public override string MatchCount( int current, int total ) => string.Format( CultureInfo.InvariantCulture, _count, current, total );

    public override string Placeholder { get; }

    public override string NoMatches { get; }

    public override string Searching { get; }

    public override string ThisPage { get; }

    public override string AllBoards { get; }

    public override string Previous { get; }

    public override string Next { get; }

    public override string Close { get; }
}
