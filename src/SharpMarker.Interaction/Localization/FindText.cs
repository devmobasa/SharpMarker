namespace SharpMarker.Interaction.Localization;

public abstract class FindText
{
    public abstract string MatchCount( int current, int total );

    public abstract string Placeholder { get; }

    public abstract string NoMatches { get; }

    public abstract string Searching { get; }

    public abstract string ThisPage { get; }

    public abstract string AllBoards { get; }

    public abstract string Previous { get; }

    public abstract string Next { get; }

    public abstract string Close { get; }
}
