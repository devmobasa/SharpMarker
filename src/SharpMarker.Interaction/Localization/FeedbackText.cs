using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public abstract class FeedbackText
{
    protected FeedbackText( IReadOnlyDictionary<ResultTextKey, string> results, Func<string, string>? transform )
    {
        Results = TextTables.Translate( results, transform );
        foreach ( var key in Enum.GetValues<ResultTextKey>( ) )
        {
            _ = Results[key];
        }
    }

    public IReadOnlyDictionary<ResultTextKey, string> Results { get; }

    public abstract string CopyPath { get; }

    public abstract string OpenFolder { get; }

    public abstract string Undo { get; }

    public abstract string Restore { get; }

    public abstract string Exit { get; }

    public abstract string Clear { get; }

    public abstract string LiveDesktop { get; }

    public abstract string Settings { get; }

    public abstract string Shortcuts { get; }

    public abstract string Edit { get; }

    public abstract string PathCopied { get; }

    public abstract string Cancel { get; }

    public abstract string ClosePanel { get; }

    public abstract string EnterNumber { get; }

    public abstract string ItemUnavailable { get; }

    public abstract string WrapWidth { get; }

    public abstract string Recoveries( int count );
}

public sealed class EnglishFeedbackText : FeedbackText
{
    private readonly string _recoveries;

    public EnglishFeedbackText( Func<string, string>? transform = null ) : base( new Dictionary<ResultTextKey, string>
    {
        [ResultTextKey.ShowAgain] = "Show again",
        [ResultTextKey.SetupCheck] = "Setup check",
        [ResultTextKey.OpenRecovery] = "Open recovery copy",
        [ResultTextKey.GoLive] = "Go live",
        [ResultTextKey.RecentRestored] = "Restored to recent sessions"
    }, transform )
    {
        transform ??= static value => value;
        CopyPath = transform( "Copy path" );
        OpenFolder = transform( "Open folder" );
        Undo = transform( "Undo" );
        Restore = transform( "Restore" );
        Exit = transform( "Exit" );
        Clear = transform( "Clear" );
        LiveDesktop = transform( "Live desktop" );
        Settings = transform( "Settings" );
        Shortcuts = transform( "Shortcuts" );
        Edit = transform( "Edit" );
        PathCopied = transform( "Path copied" );
        Cancel = transform( "Cancel" );
        ClosePanel = transform( "Close the open panel first" );
        EnterNumber = transform( "Enter a number" );
        ItemUnavailable = transform( "This item is unavailable" );
        WrapWidth = transform( "Wrap width · double-click clears" );
        _recoveries = transform( "{0} recovery copies found · Dismiss all" );
    }

    public override string CopyPath { get; }

    public override string OpenFolder { get; }

    public override string Undo { get; }

    public override string Restore { get; }

    public override string Exit { get; }

    public override string Clear { get; }

    public override string LiveDesktop { get; }

    public override string Settings { get; }

    public override string Shortcuts { get; }

    public override string Edit { get; }

    public override string PathCopied { get; }

    public override string Cancel { get; }

    public override string ClosePanel { get; }

    public override string EnterNumber { get; }

    public override string ItemUnavailable { get; }

    public override string WrapWidth { get; }

    public override string Recoveries( int count ) => string.Format( CultureInfo.InvariantCulture, _recoveries, count );
}
