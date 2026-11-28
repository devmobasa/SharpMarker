namespace SharpMarker.Config;

/// <summary>What a replay is saved as.</summary>
public enum ReplayFormat
{
    Mp4, Gif
}

/// <summary>What a replay plays: the page shown, or its board's pages in order.</summary>
public enum ReplayScope
{
    Page, Board
}

/// <summary>Which part of a page's replay is chosen.</summary>
public enum ReplayRange
{
    Everything, LastSteps, LastMinutes, SincePause, SinceClear, BetweenMarks, Custom
}

/// <summary>How fast a replay goes: a multiple of <c>drawing.replayStepMs</c>, or whatever pace fits the range into a set time.</summary>
public enum ReplaySpeed
{
    Half, Normal, Double, Quadruple, FitTenSeconds, FitThirtySeconds
}

/// <summary>How big a saved replay is. Automatic keeps to a size that shares well; the others set its height, and none goes above the screen.</summary>
public enum ReplaySize
{
    Automatic, Screen, P1080, P720, P540
}

/// <summary>What a saved replay shows behind a live page's drawing. Only a GIF can be transparent; an MP4 goes on white.</summary>
public enum ReplayLivePage
{
    White, Black, Transparent
}

/// <summary>How a replay of a board goes from one page to the next.</summary>
public enum ReplayPageTransition
{
    HardCut, FadeBlack, FadeWhite
}

/// <summary>How long each step of a replay lasts: all the same, or as long as it took to draw, with long gaps shortened.</summary>
public enum ReplayPacing
{
    EvenSteps, RealTiming
}
