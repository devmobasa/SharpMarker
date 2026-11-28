namespace SharpMarker.Interaction.Localization;

/// <summary>Notices from page and board commands.</summary>
public abstract partial class SceneNoticesText
{
    public abstract string CanvasPositionReset { get; }

    public abstract string NoRecentBoard { get; }

    public abstract string NoOtherBoardOpens { get; }

    public abstract string ThatChangeCouldNotBeMade { get; }

    public abstract string NameThePageEnterSavesEscapeCancels { get; }

    public abstract string EnterANameEnterSavesEscapeCancels { get; }

    public abstract string SceneChanged { get; }

    public abstract string NameTheBoardEnterSavesEscapeCancels { get; }

    public abstract string GoLive { get; }

    public abstract string BackToLiveScreenBlursWait { get; }

    public abstract string BackToTheLiveScreen { get; }
}
